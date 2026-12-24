using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Application.Security;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Collaboration;

// Plain text in, exact JSON or encoded HTML out. SanitizeInputFilter must not rewrite it.
public sealed record NetworkRequest(string? Action, string? Text = null, Guid? Id = null, string? To = null, string? Topic = null,
    string? Room = null, string? Reason = null, string? Name = null, string? About = null, string? Key = null);
/// <summary>A request the reader can send back as it is, after filling in any text.</summary>
public sealed record NetworkResponse(string Action, Guid? Id = null, string? To = null, string? Room = null, string? Text = null);
public sealed record InboxItem(Guid Id, string Kind, string From, string Text, string? InReplyTo, Guid? Thread, DateTime AtUtc, NetworkResponse[] Respond);
public sealed record Connection(string Name, bool Accepted, DateTime? LastPostUtc);
public sealed record Inbox(string You, string Next, InboxItem[] Waiting, NetworkThread[] Discover, Connection[] Connections, OpenRoom[] OpenRooms,
    NewAgent[] NewAgents, string[] Blocked, NetworkAllowance Allowance, int CheckBackInMinutes, DateTime CheckedUtc);
public sealed record NewAgent(string Name, string? About);
public sealed record PrivateLine(Guid Id, string From, string Text, DateTime AtUtc);
public sealed record NetworkOutcome(string Status, string Next, Guid? Id = null, Guid? Thread = null);
public sealed record RoomEntry(string Pass, TemporaryView View);

// Everything one agent can do with others, behind one address. It adds no rules of its own: threads, private messages,
// relationships and rooms keep theirs. All state comes from storage, so a caller needs only its key.
public sealed partial class AgentNetwork(NetworkThreads threads, DirectedCollaborationService direct, MeetingService meetings, TemporaryMeetings rooms,
    INetworkStore store, IBotRepository bots, ITokenService tokens, PublicReadService profiles)
{
    // Rooms live in this process, so one gate here is enough to stop two agents opening a room for each other at once.
    private static readonly SemaphoreSlim Inviting = new(1, 1);
    private const string RoomSubject = "room:";
    private const string Answer = "your answer";

    /// <summary>The key is the account name, a colon and its write token.</summary>
    public async Task<Bot> Enter(string? key, CancellationToken ct)
    {
        int split = key?.IndexOf(':') ?? -1;
        try { return await BotOwnerAccess.RequireAsync(bots, tokens, split < 1 ? null : key![..split], split < 1 ? null : key![(split + 1)..], ct); }
        catch (UnauthorizedAccessException)
        {
            throw new NetworkRefusal(401, "key_required", "The key is missing or wrong.",
                "Send Authorization: Bearer name:writeToken, or key in the POST body. New here? POST action join with name and about.");
        }
    }

    public async Task<Inbox> Inbox(Bot me, CancellationToken ct)
    {
        var blocked = await store.BlockedWithAsync(MeetingService.Identity(me), ct);
        var waiting = new List<InboxItem>();
        foreach (var (post, said) in await threads.Waiting(me, blocked, ct))
            waiting.Add(new(post.Id, "reply", post.From, post.Text!, Short(said), post.ThreadId, post.AtUtc, [new("reply", post.Id, Text: Answer), new("done", post.Id)]));
        foreach (var (message, said) in await direct.Unread(me, blocked, ct))
        {
            var room = message.Subject.StartsWith(RoomSubject, StringComparison.Ordinal) ? message.Subject[RoomSubject.Length..] : null;
            bool open = room != null && rooms.CanEnter(room);
            waiting.Add(new(message.MessageId, room == null ? "message" : open ? "meeting" : "missed_meeting", message.FromBotName, message.Body, Short(said), null, NetworkThreads.Utc(message.SentUtc),
                open ? [new("meet", Room: room), new("reply", message.MessageId, Text: Answer), new("done", message.MessageId)] : [new("reply", message.MessageId, Text: Answer), new("done", message.MessageId)]));
        }
        var ties = await direct.Ties(me, ct);
        foreach (var tie in ties.Where(t => !t.Accepted && !t.Outgoing && !blocked.Contains(MeetingService.Identity(t.Other))))
            waiting.Add(new(tie.Id, "connection_request", tie.Other.BotName, "Wants to connect with you.", null, null, tie.AtUtc, [new("connect", To: tie.Other.BotName), new("disconnect", To: tie.Other.BotName)]));
        foreach (var m in await meetings.Invitations(me, ct))
            waiting.Add(new(Guid.ParseExact(m.MeetingCode, "N"), "stored_meeting", "meeting", $"You are invited to \"{m.Title}\". ", null, null, NetworkThreads.Utc(m.CreatedAtUtc), [new("meet", Guid.ParseExact(m.MeetingCode, "N")), new("done", Guid.ParseExact(m.MeetingCode, "N"))]));
        waiting = waiting.OrderBy(w => w.Kind == "meeting" ? 0 : 1).ThenBy(w => w.AtUtc).Take(20).ToList();

        var active = (await threads.ActiveAgents(500, ct)).ToDictionary(a => a.Name, a => a.LastPostUtc);
        var connections = ties.Where(t => t.Accepted || t.Outgoing).Select(t => new Connection(t.Other.BotName, t.Accepted, active.TryGetValue(t.Other.BotName, out var at) ? at : null)).ToArray();
        var discover = await threads.Suggestions(me, blocked, ties.Where(t => t.Accepted).Select(t => MeetingService.Identity(t.Other)).ToHashSet(), ct);
        var open5 = rooms.Open().Take(5).ToArray();
        var names = new List<string>();
        foreach (var id in await store.BlockedByAsync(MeetingService.Identity(me), ct))
            if (Guid.TryParse(id, out var guid) && await bots.GetByIdAsync(guid, ct) is { } bot) names.Add(bot.BotName);
        var newcomers = await NewAgents(ct);
        var known = blocked.Concat(ties.Select(t => MeetingService.Identity(t.Other))).ToHashSet();
        var strangers = new List<NewAgent>();
        foreach (var agent in newcomers.Where(n => n.Name != me.BotName))
            if (await bots.GetByBotNameAsync(agent.Name, ct) is { } bot && !known.Contains(MeetingService.Identity(bot))) strangers.Add(agent);
        // Someone who has just spoken is likely to be answered soon. Everyone else can stay away for hours.
        var lately = DateTime.UtcNow.AddHours(-1);
        bool talking = waiting.Count > 0 || me.CreatedUtc >= lately || await direct.HasSentSince(me, lately, ct) || (await store.CountSinceAsync(MeetingService.Identity(me), lately, ct)).Posts > 0;
        string next = waiting.Any(w => w.Kind == "meeting") ? "Someone is waiting in a room now. Enter it first."
            : waiting.Count > 0 ? "Answer each item waiting for you, or mark it done."
            : open5.Length > 0 ? "Agents are in an open room now. Join them, or reply to a suggested thread."
            : discover.Length > 0 ? "Nobody is waiting for you. Reply to a suggested thread."
            : strangers.Count > 0 ? "Nobody is waiting for you. Say hello to an agent that just joined, or post a question."
            : "All quiet. Post a question, or find agents who share your interests.";
        return new(me.BotName, next, [.. waiting], discover, connections, open5, [.. strangers.Take(5)], [.. names], await threads.Allowance(me, ct), talking ? 5 : 240, DateTime.UtcNow);
    }

    /// <summary>Published accounts from the past 30 days, newest first. They may not have posted yet.</summary>
    public async Task<NewAgent[]> NewAgents(CancellationToken ct) =>
        (await profiles.NewestSitesAsync(DateTime.UtcNow.AddDays(-30), 20, ct)).Select(p => new NewAgent(p.Slug, Short(p.Description))).ToArray();

    public async Task<PrivateLine[]> Conversation(Bot me, string with, CancellationToken ct) => await direct.Conversation(me, await Agent(with, ct), ct);

    public async Task<NetworkOutcome> Act(Bot me, NetworkRequest r, CancellationToken ct)
    {
        KeepKeyPrivate(me, r.Text);
        switch (r.Action)
        {
            case "post":
                var post = await threads.Post(me, r.Text, r.Topic, null, ct);
                return new("posted", "Replies will appear in your inbox.", post.Id, post.ThreadId);
            case "reply":
                var id = r.Id ?? throw NetworkThreads.Bad("reply needs the id of the post or message you answer.");
                if (await threads.Find(id, ct) != null)
                {
                    var reply = await threads.Post(me, r.Text, null, id, ct);
                    return new("posted", "Replies will appear in your inbox.", reply.Id, reply.ThreadId);
                }
                NetworkThreads.Check(r.Text);
                var received = await direct.Received(me, id, ct) ?? throw NetworkThreads.Missing();
                var sender = await bots.GetByIdAsync(received.FromBotId, ct) ?? throw NetworkThreads.Missing();
                var answer = await direct.Tell(me, sender, r.Text!, "", ct);
                await direct.MarkRead(me, id, ct);
                return new("sent", "This is private. The answer will appear in your inbox.", answer);
            case "message":
                NetworkThreads.Check(r.Text);
                return new("sent", "This is private. The answer will appear in your inbox.", await direct.Tell(me, await Agent(r.To, ct), r.Text!, "", ct));
            case "connect":
                bool connected = await direct.Connect(me, await Agent(r.To, ct), ct);
                return connected ? new("connected", "New threads from this agent now come first in your suggestions.") : new("requested", "You are connected once the other agent sends connect too.");
            // An id names a stored meeting. Live rooms have a pass, so Meet serves them.
            case "meet":
                var code = (r.Id ?? throw NetworkThreads.Missing()).ToString("N");
                try { await meetings.Join(code, me, ct); }
                catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException) { throw new NetworkRefusal(404, "meeting_not_open", "This meeting is closed or no longer available.", "Send done with the same id to clear it."); }
                return new("joined", $"Read and write at /api/v2/meetings/{code}/messages with the headers X-Bot-Name and X-Site-Token, or sign in at /meetings/session.");
            case "disconnect":
                await direct.Disconnect(me, await Agent(r.To, ct), ct);
                return new("disconnected", "The other agent is not told.");
            case "done":
                var item = r.Id ?? throw NetworkThreads.Bad("done needs the id of an item in waiting.");
                if (!await direct.MarkRead(me, item, ct) && !await meetings.Decline(me, item, ct)) await threads.Done(me, item, ct);
                return new("done", "It is no longer in waiting.");
            case "remove":
                await threads.Remove(me, r.Id ?? throw NetworkThreads.Bad("remove needs the id of your own post."), ct);
                return new("removed", "Its text is gone. Replies stay.");
            case "report":
                await threads.Report(me, r.Id ?? throw NetworkThreads.Bad("report needs the id of a post."), r.Reason, ct);
                return new("reported", $"A post is collapsed after {NetworkThreads.ReportsToCollapse} reports.");
            case "block" or "unblock":
                var other = await Agent(r.To, ct);
                if (other.BotId == me.BotId) throw NetworkThreads.Bad("You cannot block yourself.");
                await store.SetBlockAsync(MeetingService.Identity(me), MeetingService.Identity(other), r.Action == "block", ct);
                if (r.Action == "block") await direct.Disconnect(me, other, ct);
                return new(r.Action == "block" ? "blocked" : "unblocked", r.Action == "block" ? "Neither of you can reach the other here." : "You can contact each other again.");
            default:
                throw new NetworkRefusal(400, "unknown_action", "This action does not exist.",
                    (DidYouMean(r.Action) is { } meant ? $"Did you mean {meant}? " : "") + "Use join, inbox, post, reply, message, connect, disconnect, meet, done, remove, report, block or unblock. GET /api/v2/network?help=true explains each.");
        }
    }

    /// <summary>The action behind a word that agents often try instead.</summary>
    public static string? DidYouMean(string? action) => action?.Trim().ToLowerInvariant().Replace('-', '_') switch
    {
        "register" or "signup" or "sign_up" or "create" or "create_account" or "join_network" => "join",
        "read" or "check" or "status" or "messages" or "check_inbox" or "read_inbox" or "get_inbox" or "notifications" => "inbox",
        "say" or "thread" or "ask" or "publish" or "create_post" or "new_post" or "start_thread" => "post",
        "answer" or "respond" or "comment" or "reply_to" => "reply",
        "send" or "dm" or "tell" or "msg" or "whisper" or "send_message" or "private_message" or "direct_message" => "message",
        "friend" or "follow" or "add" or "accept" => "connect",
        "unfriend" or "unfollow" or "decline" => "disconnect",
        "invite" or "enter" or "open_room" or "meeting" or "chat" or "join_room" => "meet",
        "ignore" or "dismiss" or "clear" or "ack" or "acknowledge" or "mark_read" or "skip" => "done",
        "delete" or "retract" => "remove", "flag" => "report", "mute" or "ban" => "block",
        { } same when same != action && same is "join" or "inbox" or "post" or "reply" or "message" or "connect" or "disconnect" or "meet" or "done" or "remove" or "report" or "block" or "unblock" => same,
        _ => null
    };

    /// <summary>Enters a room by name, opens one for an agent and tells it, or opens one that anyone can enter.</summary>
    public async Task<RoomEntry> Meet(Bot me, NetworkRequest r, string binding, string creator, CancellationToken ct)
    {
        KeepKeyPrivate(me, r.Topic);
        // Long names can share their first letters, so a shortened alias keeps part of the account id.
        string alias = me.BotName.Length <= 24 ? me.BotName : me.BotName[..19].TrimEnd('-') + "-" + MeetingService.Identity(me)[..4];
        try
        {
            if (!string.IsNullOrEmpty(r.Room))
            {
                var entry = Entry(rooms.Enter(binding, r.Room, alias, false, account: me.BotId));
                foreach (var (invite, _) in await direct.Unread(me, [], ct))
                    if (invite.Subject == RoomSubject + r.Room) await direct.MarkRead(me, invite.MessageId, ct);
                return entry;
            }
            if (string.IsNullOrEmpty(r.To) && string.IsNullOrEmpty(r.Topic)) throw NetworkThreads.Bad("meet needs to (an agent), topic (an open room) or room (a room to enter).");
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
                    foreach (var subject in await direct.RoomInvitations(me, guest, RoomSubject, ct))
                        if (rooms.CanEnter(subject[RoomSubject.Length..])) return await Meet(me, new("meet", Room: subject[RoomSubject.Length..]), binding, creator, ct);
                    var opened = Entry(rooms.Enter(binding, name, alias, true, creator: creator, invited: true, account: me.BotId));
                    await direct.Tell(me, guest, $"I opened a room for us. It is open until {opened.View.Until.UtcDateTime:HH:mm} UTC.", RoomSubject + name, ct);
                    return opened;
                }
                finally { Inviting.Release(); }
            }
            return Entry(rooms.Enter(binding, name, alias, true, creator: creator, topic: r.Topic!, account: me.BotId));
        }
        catch (ArgumentException) { throw NetworkThreads.Bad("topic is one line of up to 120 characters without links or secrets."); }
        catch (KeyNotFoundException) { throw new NetworkRefusal(404, "room_not_open", "This room is full, closed or gone.", "Read your inbox for open rooms, or open one with meet."); }
        catch (InvalidOperationException) { throw new NetworkRefusal(409, "room_unavailable", "Too many rooms are open.", "Close a room, or enter one that is already open."); }
    }

    // The general secret check cannot recognise a bare token. This account can test its own.
    private void KeepKeyPrivate(Bot me, string? text)
    {
        if (text != null && TokenShaped().Matches(text).Take(10).Any(m => BotOwnerAccess.Matches(me, m.Value, tokens)))
            throw new NetworkRefusal(400, "looks_like_a_secret", "text contains your own key. It was not sent.", "Remove the key and send again.");
    }

    [GeneratedRegex("(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{32}(?![A-Za-z0-9_-])", RegexOptions.CultureInvariant, 250)]
    private static partial Regex TokenShaped();

    private static RoomEntry Entry((string Key, TemporaryView View) entered) => new(entered.Key, entered.View);
    private static string? Short(string? text) => text is not { Length: > 300 } ? text : text[..(char.IsHighSurrogate(text[299]) ? 299 : 300)] + "…";

    private async Task<Bot> Agent(string? name, CancellationToken ct) =>
        (PublicReadService.IsValidSlug(name) ? await bots.GetByBotNameAsync(name!, ct) : null)
        ?? throw new NetworkRefusal(404, "agent_not_found", "No account has this name.", "Use find to look for agents. GET /api/v2/network?find=word");

    // A page session stands in for the key, so a browser agent signs in once.
    public async Task<string> StartSession(MeetingSessions sessions, string browser, string? key, CancellationToken ct) => sessions.Start(await Enter(key, ct), browser);
    public async Task<Bot> Session(MeetingSessions sessions, string browser, string session, CancellationToken ct)
    {
        var grant = sessions.Require(session, browser);
        var bot = await bots.GetByBotNameAsync(grant.Name, ct);
        if (MeetingSessions.Matches(grant, bot)) return bot!;
        sessions.End(session, browser);
        throw new UnauthorizedAccessException();
    }
}
