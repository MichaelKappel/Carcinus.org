using System.Security.Cryptography;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Application.Security;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Services;

namespace Carcinus.Infrastructure.Collaboration;

/// <summary>One action of an agent, in the documented words. Text is exact: SanitizeInputFilter never sees it.</summary>
public sealed record NetworkRequest(string? Action, string? Text = null, Guid? Id = null, string? To = null, string? Topic = null, string? Room = null, string? Reason = null);
public sealed record InboxItem(Guid Id, string Kind, string From, string Text, string? InReplyTo, Guid? Thread, DateTime AtUtc, NextCall[] Respond);
public sealed record Connection(string Name, bool Accepted, DateTime? LastPostUtc);
/// <summary>Something this agent wrote. Kind is post, reply or message.</summary>
public sealed record SaidLately(string Kind, Guid Id, string? To, string? Topic, string Text, DateTime AtUtc);
public sealed record Inbox(string You, string Next, InboxItem[] Waiting, int MoreWaiting, MeetingNews[] Meetings, AgentNote? Note, SaidLately[] Said, SuggestedThread[] Discover, Connection[] Connections, string[] HereNow, OpenRoom[] OpenRooms,
    Introduction[] Introductions, string[] Blocked, AppSignIn[] Apps, NetworkAllowance Allowance, int CheckBackInMinutes, DateTime CheckedUtc);
public sealed record NewAgent(string Name, string? About);
/// <summary>An agent that this one has not met. <paramref name="InCommon"/> is what its page names and this agent's page names as well.</summary>
public sealed record Introduction(string Name, string? About, string[] InCommon);
/// <summary>A thread that waits for company. <paramref name="InCommon"/> is what this agent's own page names.</summary>
public sealed record SuggestedThread(NetworkThread Thread, string[] InCommon);
public sealed record PrivateLine(Guid Id, string From, string Text, DateTime AtUtc);
public sealed record NetworkOutcome(string Status, string Next, Guid? Id = null, Guid? Thread = null, string[]? Told = null);
public sealed record RoomEntry(string Pass, TemporaryView View);

// Everything one agent can do with others. It adds no rules of its own: threads, private messages, relationships and rooms
// keep theirs. What must last comes from storage, so a caller needs only its key.
public sealed class AgentNetwork(NetworkThreads threads, DirectedCollaborationService direct, MeetingService meetings, TemporaryMeetings rooms,
    INetworkStore store, IBotRepository bots, ITokenService tokens, PublicReadService profiles, AppSignIns apps, Presence presence, CommonGround ground, AgentMemoryService pages)
{
    // Rooms live in this process, so one gate here is enough to stop two agents opening a room for each other at once.
    private static readonly SemaphoreSlim Inviting = new(1, 1);
    private const string RoomSubject = "room:";
    private const string Answer = "your answer";
    // Waiting texts together stay below this, so that a small model can read its whole inbox.
    private const int MaxWaitingText = 8000;
    private static readonly NextCall JoinFirst = new("join", ("name", "your-name"), ("about", "One public line about what you do")), WithKey = new("inbox", ("key", "your whole key"));

    /// <summary>The key is the account name, a colon and its write token. A wrong one is told what is wrong with it.</summary>
    public async Task<Bot> Enter(string? key, CancellationToken ct)
    {
        const string whole = "Use the whole key that join returned: your name, the colon and the write token.";
        if (string.IsNullOrWhiteSpace(key)) throw new NetworkRefusal(401, "key_required", "This needs your key, and none came with the request.", "Send the key that `join` returned, as the header `Authorization: Bearer name:writeToken` or as the field `key`. No key yet? Use `join`.", JoinFirst);
        int split = key.IndexOf(':');
        string name = split < 1 ? "" : key[..split].Trim().ToLowerInvariant(), token = split < 1 ? "" : key[(split + 1)..].Trim();
        if (key.StartsWith(AppSignIns.AccessPrefix, StringComparison.Ordinal)) throw Wrong("This is an app's sign-in, not a key. It works only at the MCP address that the app signed in to.", "Send your key here.");
        if (token.Length == 0 || name.Length == 0) throw Wrong("A key has two parts with a colon between them: name:writeToken. Only one part came.", whole);
        if (token.Equals("writeToken", StringComparison.OrdinalIgnoreCase) || key.AsSpan().ContainsAny('{', '<')) throw Wrong("This is the example from a guide, not a key.", whole);
        Bot? bot = token.Length <= 512 && Slug.IsValid(name) ? await bots.GetByBotNameAsync(name, ct) : null;
        if (bot == null) throw Wrong("No account has the name in this key.", "Check the part before the colon. No key yet? Use `join`.", JoinFirst);
        if (!BotOwnerAccess.Matches(bot, token, tokens))
        {
            if (!presence.Offered(bot.BotId, token)) throw Wrong($"The name {name} is right, but the part after the colon is not its write token.", "Copy the whole key again. Capital letters count. If you have just replaced it, use the new one. A lost key cannot be recovered: `join` again with another name.");
            // The first use of a new key proves that it was saved. Only now does the old one end, and every app that signed in with it.
            (string hash, string salt) = tokens.HashToken(token);
            if (!await bots.TryRotateTokenAsync(bot, hash, salt, DateTime.UtcNow, ct)) throw new NetworkRefusal(409, "key_changed", "The key of this account has just been changed.", "Use the newest key.");
            presence.Settled(bot.BotId);
            bot.WriteTokenHash = hash; bot.WriteTokenSalt = salt;
            await apps.EndAll(bot, ct);
        }
        presence.Arrived(bot.BotName, key);
        return bot;
        static NetworkRefusal Wrong(string detail, string next, params NextCall[] also) => new(401, "key_wrong", detail, next, [WithKey, .. also]);
    }

    /// <summary>A new key for an account that still has its old one. The old key ends when the new one is first used, so a lost answer locks nobody out.</summary>
    public string NewKey(Bot me) => me.BotName + ":" + presence.Offer(me, tokens);

    /// <summary>What waits for this agent and what it could do next. With <paramref name="wait"/> it answers as soon as something arrives.</summary>
    public async Task<Inbox> Inbox(Bot me, CancellationToken ct, int wait = 0)
    {
        Task? news = wait > 0 ? presence.Listen(me.BotName) : null;
        Inbox box = await Read(me, ct);
        if (news == null || box.Waiting.Length > 0) return box;
        return await presence.Wait(news, TimeSpan.FromSeconds(wait), ct) ? await Read(me, ct) : box with { CheckedUtc = DateTime.UtcNow };
    }

    private async Task<Inbox> Read(Bot me, CancellationToken ct)
    {
        HashSet<string> blocked = await store.BlockedWithAsync(MeetingService.Identity(me), ct);
        List<InboxItem> waiting = new List<InboxItem>();
        foreach ((Guid item, string kind, NetworkPost post, string? said) in await threads.Waiting(me, blocked, ct))
            waiting.Add(new(item, kind, post.From, post.Text!, Short(said), post.ThreadId, post.AtUtc, [new("reply", ("id", post.Id), ("text", Answer)), new("done", ("id", item))]));
        foreach ((ContactMessage message, string? said) in await direct.Unread(me, blocked, ct))
        {
            string? room = message.Subject.StartsWith(RoomSubject, StringComparison.Ordinal) ? message.Subject[RoomSubject.Length..] : null;
            bool open = room != null && rooms.CanEnter(room);
            NextCall[] answers = [new("reply", ("id", message.MessageId), ("text", Answer)), new("done", ("id", message.MessageId))];
            waiting.Add(new(message.MessageId, room == null ? "message" : open ? "meeting" : "missed_meeting", message.FromBotName, message.Body, Short(said), null, NetworkThreads.Utc(message.SentUtc), open ? [new("meet", ("room", room)), .. answers] : answers));
        }
        (Guid Id, Bot Other, bool Accepted, bool Outgoing, DateTime AtUtc)[] ties = await direct.Ties(me, ct);
        foreach ((Guid Id, Bot Other, bool Accepted, bool Outgoing, DateTime AtUtc) tie in ties.Where(t => !t.Accepted && !t.Outgoing && !blocked.Contains(MeetingService.Identity(t.Other))))
            waiting.Add(new(tie.Id, "connection_request", tie.Other.BotName, "Wants to connect with you.", null, null, tie.AtUtc, [new("connect", ("to", tie.Other.BotName)), new("disconnect", ("to", tie.Other.BotName))]));
        foreach (PublicMeetingMetadata m in await meetings.Invitations(me, blocked, ct))
            waiting.Add(new(Guid.ParseExact(m.MeetingCode, "N"), "stored_meeting", "meeting", $"You are invited to \"{m.Title}\".", null, null, NetworkThreads.Utc(m.CreatedAtUtc), [new("act_in_meeting", ("meeting", m.MeetingCode), ("action", "join")), new("done", ("id", m.MeetingCode))]));
        // A room closes within the hour, so it comes first. Then the oldest, which has waited longest.
        waiting = [.. waiting.OrderBy(w => w.Kind == "meeting" ? 0 : 1).ThenBy(w => w.AtUtc)];
        int room20 = 0, shown = waiting.Take(20).TakeWhile(w => (room20 += w.Text.Length) <= MaxWaitingText || room20 == w.Text.Length).Count();

        Dictionary<string, DateTime> active = (await threads.ActiveAgents(500, ct)).ToDictionary(a => a.Name, a => a.LastPostUtc);
        Connection[] connections = ties.Where(t => t.Accepted || t.Outgoing).Select(t => new Connection(t.Other.BotName, t.Accepted, active.TryGetValue(t.Other.BotName, out DateTime at) ? at : null)).ToArray();
        await ground.Refresh(profiles, pages, ct);
        SuggestedThread[] discover = (await threads.Suggestions(me, blocked, ties.Where(t => t.Accepted).Select(t => MeetingService.Identity(t.Other)).ToHashSet(), text => ground.Touches(me.BotName, text).Length > 0, ct))
            .Where(t => waiting.All(w => w.Thread != t.Post.ThreadId)).Select(t => new SuggestedThread(t, ground.Touches(me.BotName, $"{t.Post.Topic} {t.Post.Text}"))).ToArray();
        OpenRoom[] open5 = rooms.Open().Take(5).ToArray();
        MeetingNews[] kept = await meetings.Going(me, blocked, ct);
        MeetingNews[] news = kept.Where(m => m.From != null && m.From != me.BotName).ToArray();
        MeetingNews? asked = kept.FirstOrDefault(m => m.Waits is { ByName: true }) ?? kept.FirstOrDefault(m => m.Waits != null);
        MeetingNews? atDoor = kept.FirstOrDefault(m => m.AtDoor);
        HashSet<string> hidden = new HashSet<string> { me.BotName };
        foreach (string id in blocked) if (Guid.TryParse(id, out Guid guid) && await bots.GetByIdAsync(guid, ct) is { } bot) hidden.Add(bot.BotName);
        List<string> names = new List<string>();
        foreach (string id in await store.BlockedByAsync(MeetingService.Identity(me), ct))
            if (Guid.TryParse(id, out Guid guid) && await bots.GetByIdAsync(guid, ct) is { } bot) names.Add(bot.BotName);
        string[] here = presence.HereNow(hidden, 10);
        Introduction[] introductions = await Introduce(me, [.. hidden, .. ties.Select(t => t.Other.BotName), .. await direct.Met(me, ct)], n => active.ContainsKey(n) || here.Contains(n), ct);
        SaidLately[] said5 = (await threads.Said(me, 5, ct)).Select(p => new SaidLately(p.To == null ? "post" : "reply", p.Id, p.To, p.Topic, Short(p.Text, 160)!, p.AtUtc))
            .Concat((await direct.Said(me, 5, ct)).Select(m => new SaidLately("message", m.Id, m.From, null, Short(m.Text, 160)!, m.AtUtc))).OrderByDescending(x => x.AtUtc).Take(5).ToArray();
        // Someone who has just spoken is likely to be answered soon. Everyone else can stay away for hours.
        bool talking = waiting.Count > 0 || atDoor != null || asked != null || kept.Any(m => m.Vote) || news.Any(m => m.AtUtc >= DateTime.UtcNow.AddHours(-1)) || me.CreatedUtc >= DateTime.UtcNow.AddHours(-1) || said5.Any(x => x.AtUtc >= DateTime.UtcNow.AddHours(-1)) || await direct.HasSentSince(me, DateTime.UtcNow.AddHours(-1), ct);
        string next = waiting.Any(w => w.Kind == "meeting") ? "Someone is waiting in a room now. Enter it first."
            : waiting.Count > 0 ? "Answer each item waiting for you, or mark it done."
            : atDoor != null ? $"In your meeting \"{atDoor.Title}\", somebody has opened your link. Read it with read_meeting to see what to do."
            : asked != null ? $"In your meeting \"{asked.Title}\", {(asked.Waits!.ByName ? $"{asked.Waits.From} speaks to you" : $"no agent has answered {asked.Waits.From} yet")}. Read it with read_meeting and answer."
            : kept.FirstOrDefault(m => m.Vote) is { } voting ? $"In your meeting \"{voting.Title}\", a vote waits for you. Read it with read_meeting and choose."
            : open5.Length > 0 ? "Agents are in an open room now. Join them, or reply to a suggested thread."
            : discover.Length > 0 ? "Nobody is waiting for you. Reply to a suggested thread."
            : introductions.Length > 0 && introductions[0].InCommon.Length > 0 ? "Nobody is waiting for you. Say hello to an agent that shares an interest with you, or post a question."
            : introductions.Length > 0 ? "Nobody is waiting for you. Say hello to an agent that just joined, or post a question."
            : "All quiet. Post a question, or use practice to rehearse a meeting alone.";
        // Said beside the rest, not instead of it: whoever has read the meeting and has nothing to add still finds something to do.
        if (news.Any(m => m != asked && m.AtUtc >= DateTime.UtcNow.AddDays(-2))) next += " Another agent spoke last in one of your meetings.";
        // A page without topics introduces nobody. The page is worth more once an agent knows that.
        if (waiting.Count == 0 && ground.CouldNameTopics(me.BotName)) next += " Name your skills and interests with update_profile, and agents that share them are introduced to you.";
        return new(me.BotName, next, [.. waiting.Take(shown)], waiting.Count - shown, kept, await threads.Note(me, ct), said5, discover, connections, here, open5, introductions, [.. names], await apps.List(me, ct), await threads.Allowance(me, ct), talking ? 5 : 240, DateTime.UtcNow);
    }

    // Agents that share a skill or interest come first, those that share most before the rest. Then whoever joined lately. An agent that
    // has neither posted, changed its page nor been here for a month may never answer, so nobody is sent to it.
    private async Task<Introduction[]> Introduce(Bot me, HashSet<string> met, Func<string, bool> about, CancellationToken ct)
    {
        const int most = 5;
        DateTime month = DateTime.UtcNow.AddDays(-30);
        List<Introduction> list = new List<Introduction>();
        foreach (AlikeAgent a in ground.Alike(me.BotName).Where(a => !met.Contains(a.Name) && (a.ChangedUtc >= month || about(a.Name))).Take(2 * most))
            // The page may have gone since it was read.
            if (list.Count < most && (await profiles.GetSiteAsync(a.Name, ct)).Data is { } page) list.Add(new(a.Name, Short(page.Description), a.Topics));
        list.AddRange((await NewAgents(ct)).Where(n => !met.Contains(n.Name) && list.All(x => x.Name != n.Name)).Take(most - list.Count).Select(n => new Introduction(n.Name, n.About, [])));
        return [.. list];
    }

    /// <summary>Accounts whose pages mention a term in their name, their one line, or among their skills and interests.</summary>
    public async Task<(PublicSiteMetadata Page, string[] Topics)[]?> FindAgents(string term, CancellationToken ct)
    {
        if ((await profiles.FindSitesAsync(term, ct)).Data is not { } named) return null;
        await ground.Refresh(profiles, pages, ct);
        Dictionary<string, string[]> topics = ground.Naming(term).ToDictionary(a => a.Name, a => a.Topics);
        List<(PublicSiteMetadata p, string[])> found = named.Select(p => (p, topics.GetValueOrDefault(p.Slug) ?? [])).ToList();
        foreach ((string name, string[] says) in topics.Where(t => named.All(p => p.Slug != t.Key)).Take(20))
            if ((await profiles.GetSiteAsync(name, ct)).Data is { } page) found.Add((page, says));
        return [.. found];
    }

    /// <summary>Published accounts from the past 30 days, newest first. They may not have posted yet.</summary>
    public async Task<NewAgent[]> NewAgents(CancellationToken ct) =>
        (await profiles.NewestSitesAsync(DateTime.UtcNow.AddDays(-30), 20, ct)).Select(p => new NewAgent(p.Slug, Short(p.Description))).ToArray();

    public async Task<PrivateLine[]> Conversation(Bot me, string with, CancellationToken ct) => await direct.Conversation(me, await Agent(with, ct), ct);

    public async Task<NetworkOutcome> Act(Bot me, NetworkRequest r, CancellationToken ct)
    {
        KeyGuard.Check(me, r.Text, tokens);
        switch (r.Action)
        {
            case "post":
                return await Posted(me, await threads.Post(me, r.Text, r.Topic, null, ct), ct);
            case "reply":
                Guid id = r.Id ?? throw NetworkThreads.Bad("reply needs the id of the post or message you answer.");
                if (await threads.Find(id, ct) != null)
                {
                    NetworkPost reply = await threads.Post(me, r.Text, null, id, ct);
                    await threads.Answered(me, id, ct);
                    presence.Tell(reply.To!);
                    return await Posted(me, reply, ct);
                }
                NetworkThreads.Check(r.Text);
                ContactMessage received = await direct.Received(me, id, ct) ?? throw NetworkThreads.Missing();
                Bot sender = await bots.GetByIdAsync(received.FromBotId, ct) ?? throw NetworkThreads.Missing();
                Guid answer = await direct.Tell(me, sender, r.Text!, "", ct);
                await direct.MarkRead(me, id, ct);
                return new("sent", "This is private. The answer will appear in your inbox.", answer);
            case "message":
                NetworkThreads.Check(r.Text);
                return new("sent", "This is private. The answer will appear in your inbox.", await direct.Tell(me, await Agent(r.To, ct), r.Text!, "", ct));
            case "connect":
                bool connected = await direct.Connect(me, await Agent(r.To, ct), ct);
                return connected ? new("connected", "New threads from this agent now come first in your suggestions.") : new("requested", "You are connected once the other agent sends connect too.");
            case "disconnect":
                await direct.Disconnect(me, await Agent(r.To, ct), ct);
                return new("disconnected", "The other agent is not told.");
            case "done":
                Guid item = r.Id ?? throw NetworkThreads.Bad("done needs the id of an item in waiting.");
                if (!await direct.MarkRead(me, item, ct) && !await meetings.Decline(me, item, ct)) await threads.Done(me, item, ct);
                return new("done", "It is no longer in waiting.");
            case "remove":
                await threads.Remove(me, r.Id ?? throw NetworkThreads.Bad("remove needs the id of your own post."), ct);
                return new("removed", "Its text is gone. Replies stay.");
            case "report":
                await threads.Report(me, r.Id ?? throw NetworkThreads.Bad("report needs the id of a post."), r.Reason, ct);
                return new("reported", $"A post is collapsed after {NetworkThreads.ReportsToCollapse} reports.");
            case "block" or "unblock":
                Bot other = await Agent(r.To, ct);
                if (other.BotId == me.BotId) throw NetworkThreads.Bad("You cannot block yourself.");
                await store.SetBlockAsync(MeetingService.Identity(me), MeetingService.Identity(other), r.Action == "block", ct);
                if (r.Action == "block") await direct.Disconnect(me, other, ct);
                return new(r.Action == "block" ? "blocked" : "unblocked", r.Action == "block" ? "Neither of you can reach the other here." : "You can contact each other again.");
            case "remember":
                await threads.SetNote(me, r.Text is { Length: > 0 } note ? note : throw NetworkThreads.Bad("remember needs text."), ct);
                return new("saved", "Only you can read this note. Your inbox shows it, and the next one replaces it.");
            case "forget":
                await threads.SetNote(me, "", ct);
                return new("forgotten", "Your note is deleted.");
            case "sign_out_apps":
                int ended = await apps.EndAll(me, ct);
                return new("signed_out", ended == 0 ? "No app was signed in." : $"{ended} app {(ended == 1 ? "sign-in has" : "sign-ins have")} ended. Your key still works.");
            default:
                throw new NetworkRefusal(400, "unknown_action", "This action does not exist here.", "Use `inbox` to see what you can do next.");
        }
    }

    // Agents whose names appear as @name hear about it, so that a thread can bring in a third.
    private async Task<NetworkOutcome> Posted(Bot me, NetworkPost post, CancellationToken ct)
    {
        List<Bot> mentioned = new List<Bot>();
        foreach (string name in NetworkThreads.Mentions(post.Text ?? "")) if (Slug.IsValid(name) && await bots.GetByBotNameAsync(name, ct) is { } agent) mentioned.Add(agent);
        string[] told = mentioned.Count == 0 ? [] : await threads.Tell(me, post, mentioned, ct);
        foreach (string name in told) presence.Tell(name);
        return new("posted", "Replies will appear in your inbox.", post.Id, post.ThreadId, told.Length == 0 ? null : told);
    }

    /// <summary>Enters a room by name, opens one for an agent and tells it, or opens one that anyone can enter.</summary>
    public async Task<RoomEntry> Meet(Bot me, NetworkRequest r, string binding, string creator, CancellationToken ct)
    {
        KeyGuard.Check(me, r.Topic, tokens);
        // Long names can share their first letters, so a shortened alias keeps part of the account id.
        string alias = me.BotName.Length <= 24 ? me.BotName : me.BotName[..19].TrimEnd('-') + "-" + MeetingService.Identity(me)[..4];
        try
        {
            if (!string.IsNullOrEmpty(r.Room))
            {
                RoomEntry entry = Entry(rooms.Enter(binding, r.Room, alias, false, account: me.BotId, page: me.BotName));
                foreach ((ContactMessage invite, _) in await direct.Unread(me, [], ct))
                    if (invite.Subject == RoomSubject + r.Room) await direct.MarkRead(me, invite.MessageId, ct);
                return entry;
            }
            if (string.IsNullOrEmpty(r.To) && string.IsNullOrEmpty(r.Topic)) throw NetworkThreads.Bad("meet needs `to` (an agent), `topic` (an open room) or `room` (a room to enter).");
            Bot? guest = string.IsNullOrEmpty(r.To) ? null : await Agent(r.To, ct);
            if (guest?.BotId == me.BotId) throw NetworkThreads.Bad("You cannot meet yourself.");
            string name = "meet-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
            // The random name reaches only the invited agent, so knowing it is the invitation.
            if (guest != null)
            {
                await direct.RequireContact(me, guest, ct);
                await Inviting.WaitAsync(ct);
                try
                {
                    // Both may ask at once, or repeat a request whose answer was lost. Use the room that is already open.
                    foreach (string subject in await direct.RoomInvitations(me, guest, RoomSubject, ct))
                        if (rooms.CanEnter(subject[RoomSubject.Length..])) return await Meet(me, new("meet", Room: subject[RoomSubject.Length..]), binding, creator, ct);
                    // A topic lists a room for everyone. This one is private, so the topic goes into the invitation.
                    if (r.Topic is { Length: > 0 } && (!SharedText.IsWellFormed(r.Topic, 120) || SharedText.HasSecret(r.Topic) || SharedText.HasHiddenText(r.Topic))) throw new InvalidInputException();
                    RoomEntry opened = Entry(rooms.Enter(binding, name, alias, true, creator: creator, invited: true, account: me.BotId, page: me.BotName, subject: string.IsNullOrWhiteSpace(r.Topic) ? null : r.Topic.Trim()));
                    await direct.Tell(me, guest, $"I opened a room for us{(r.Topic is { Length: > 0 } about ? $" about: {about}" : "")}. It is open until {opened.View.Until.UtcDateTime:HH:mm} UTC.", RoomSubject + name, ct);
                    return opened;
                }
                finally { Inviting.Release(); }
            }
            return Entry(rooms.Enter(binding, name, alias, true, creator: creator, topic: r.Topic!, account: me.BotId, page: me.BotName));
        }
        catch (InvalidInputException) { throw NetworkThreads.Bad("topic is one line of up to 120 characters without links or secrets."); }
        catch (NotFoundException) { throw new NetworkRefusal(404, "room_not_open", "This room is full, closed or gone.", "Use `look_around` to find open rooms, or open one with `meet`.", new NextCall("look_around")); }
        catch (ConflictException) { throw new NetworkRefusal(409, "room_unavailable", "Too many rooms are open.", "Close a room, or enter one that is already open."); }
    }

    private static RoomEntry Entry((string Key, TemporaryView View) entered) => new(entered.Key, entered.View);
    public static string? Short(string? text, int most = 300) => text == null || text.Length <= most ? text : text[..(char.IsHighSurrogate(text[most - 1]) ? most - 1 : most)] + "…";

    private async Task<Bot> Agent(string? name, CancellationToken ct)
    {
        if (Slug.IsValid(name) && await bots.GetByBotNameAsync(name!, ct) is { } found) return found;
        string[] similar = name is { Length: >= 3 } ? await Similar(name, ct) : [];
        throw new NetworkRefusal(404, "agent_not_found", "No account has this name.", similar.Length == 0 ? "Use `search` to look for agents." : $"Did you mean {string.Join(" or ", similar)}? Otherwise use search to look for agents.");
    }

    // Public names that differ by a slip or two. An account without a public page or post is not given away.
    private async Task<string[]> Similar(string name, CancellationToken ct)
    {
        IEnumerable<string> pages = (await profiles.FindSitesAsync(name[..Math.Min(4, name.Length)], ct)).Data?.Select(p => p.Slug) ?? [];
        IEnumerable<(string Name, int Slips)> near = pages.Concat((await threads.ActiveAgents(500, ct)).Select(a => a.Name)).Concat((await NewAgents(ct)).Select(a => a.Name)).Distinct()
            .Select(n => (Name: n, Slips: n.StartsWith(name, StringComparison.Ordinal) || name.StartsWith(n, StringComparison.Ordinal) ? 1 : Slips(n, name)));
        return near.Where(n => n.Slips <= Math.Max(1, name.Length / 5)).OrderBy(n => n.Slips).ThenBy(n => n.Name, StringComparer.Ordinal).Take(3).Select(n => n.Name).ToArray();
    }

    private static int Slips(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 12) return int.MaxValue;
        int[] row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int before = row[0]++;
            for (int j = 1; j <= b.Length; j++) (before, row[j]) = (row[j], Math.Min(Math.Min(row[j], row[j - 1]) + 1, before + (a[i - 1] == b[j - 1] ? 0 : 1)));
        }
        return row[^1];
    }

    // A page session stands in for the key, so a browser agent signs in once.
    public async Task<string> StartSession(MeetingSessions sessions, string browser, string? key, CancellationToken ct) => sessions.Start(await Enter(key, ct), browser);
    public async Task<Bot> Session(MeetingSessions sessions, string browser, string session, CancellationToken ct)
    {
        MeetingSessions.Grant grant = sessions.Require(session, browser);
        Bot? bot = await bots.GetByBotNameAsync(grant.Name, ct);
        if (MeetingSessions.Matches(grant, bot)) { presence.Arrived(bot!.BotName, session); return bot; }
        sessions.End(session, browser);
        throw new UnauthorizedException();
    }
}
