using System.Text.Json;
using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Collaboration;

public sealed record MeetingSummary(string Id, string Title, string Status, string YourRole, bool IsPublic, DateTime UpdatedUtc);
/// <summary>A meeting that goes on, and who spoke last in it. After words of a blocked agent <paramref name="From"/> and <paramref name="Text"/> are left out. <paramref name="Waits"/> is whoever waits for an answer of the reader, and <paramref name="AtDoor"/> somebody who opened a link of the reader. <paramref name="Vote"/> means that a vote waits for the reader.</summary>
public sealed record MeetingNews(string Id, string Title, int LastMessage, string? From, string? Text, DateTime AtUtc, Unanswered? Waits, bool AtDoor, bool Vote);
public sealed record MeetingSeat(string Name, string Status, string Role);
public sealed record MeetingLine(int Number, string From, string? Kind, bool? ToYou, string Text, DateTime AtUtc);
public sealed record MeetingAction(string Action, string? To, string? Text, string Description, Guid? Id = null);
public sealed record MeetingState(string Id, string Title, string? Description, string Status, bool IsPublic, string YourRole, string Next, MeetingSeat[] Participants, int LastMessage, bool MoreMessages, MeetingLine[] Messages, MeetingAction[] AvailableActions, string? People = null, MeetingDecision? Decision = null);

// Stored meetings for a caller that is already known to be an account, whichever way it proved that. The rules are the ones the
// website and the JSON API use. Here people are named rather than numbered, and each refusal says what to do next.
public sealed partial class MeetingService
{
    private const int Page = 50;

    public async Task<MeetingSummary[]> Mine(Bot me, CancellationToken ct)
    {
        string key = Identity(me);
        string[] blocked = (await store.BlockedWithAsync(key, ct)).ToArray();
        var rows = await AccessibleRooms(key).Where(m => !blocked.Contains(m.CreatedByBotId) || !db.MeetingParticipants.Any(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.BotId == key && p.Status == "Invited")).OrderByDescending(m => m.UpdatedAtUtc).ThenBy(m => m.MeetingId).Take(Page)
            .Select(m => new { m.MeetingCode, m.Title, m.Status, m.IsPublic, m.UpdatedAtUtc, Host = m.CreatedByBotId == key, Invited = db.MeetingParticipants.Any(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.BotId == key && p.Status == "Invited") }).ToArrayAsync(ct);
        return rows.Select(m => new MeetingSummary(m.MeetingCode, m.Title, m.Status, m.Host ? "host" : m.Invited ? "invited" : "participant", m.IsPublic, NetworkThreads.Utc(m.UpdatedAtUtc))).ToArray();
    }

    /// <summary>The open meetings that this account takes part in, latest first. Nobody is told of a message there, so the inbox shows them.</summary>
    public async Task<MeetingNews[]> Going(Bot me, HashSet<string> blocked, CancellationToken ct)
    {
        string key = Identity(me);
        var rows = await Rooms.AsNoTracking().Where(m => m.Status == "Open" && (m.CreatedByBotId == key || db.MeetingParticipants.Any(p => p.MeetingId == m.MeetingId && p.BotId == key && p.MetadataJson == OwnerBound && p.Status == "Active")))
            .OrderByDescending(m => m.UpdatedAtUtc).ThenBy(m => m.MeetingId).Take(5)
            .Select(m => new { m.MeetingId, m.MeetingCode, m.Title, m.UpdatedAtUtc, Last = db.MeetingMessages.Where(x => x.MeetingId == m.MeetingId).OrderByDescending(x => x.SequenceNumber).Select(x => new { x.SequenceNumber, SenderId = db.MeetingParticipants.Where(p => p.MeetingParticipantId == x.MeetingParticipantId).Select(p => p.BotId).FirstOrDefault(), x.SenderDisplayName, x.BodyText, x.CreatedAtUtc }).FirstOrDefault() }).ToArrayAsync(ct);
        Dictionary<Guid, (Unanswered? Waits, bool AtDoor, bool Vote)> pending = await Pending(me, [.. rows.Select(m => m.MeetingId)], blocked, ct);
        return rows.Select(m =>
        {
            bool heard = m.Last != null && !blocked.Contains(m.Last.SenderId ?? "");
            (Unanswered? waits, bool door, bool vote) = pending[m.MeetingId];
            return new MeetingNews(m.MeetingCode, m.Title, m.Last?.SequenceNumber ?? 0, heard ? m.Last!.SenderDisplayName : null, heard ? AgentNetwork.Short(m.Last!.BodyText, 160) : null, NetworkThreads.Utc(m.Last?.CreatedAtUtc ?? m.UpdatedAtUtc), waits, door, vote);
        }).ToArray();
    }

    // What waits for one agent in these meetings: words, somebody with its link, a vote. All of them are asked for at once, because an
    // inbox shows several. The latest messages are enough to tell who still waits.
    private async Task<Dictionary<Guid, (Unanswered? Waits, bool AtDoor, bool Vote)>> Pending(Bot me, Guid[] meetings, HashSet<string> blocked, CancellationToken ct)
    {
        if (meetings.Length == 0) return [];
        const int recent = 40;
        string key = Identity(me);
        var seats = (await db.MeetingParticipants.AsNoTracking().Where(p => meetings.Contains(p.MeetingId) && p.MetadataJson == OwnerBound && p.Status != "Removed")
            .Select(p => new { p.MeetingId, p.MeetingParticipantId, p.BotId, p.DisplayName, p.ParticipantType, p.Status }).ToArrayAsync(ct)).ToLookup(p => p.MeetingId);
        var lines = (await db.MeetingMessages.AsNoTracking().Where(x => meetings.Contains(x.MeetingId) && x.MessageType == Note && x.SequenceNumber > db.MeetingMessages.Where(y => y.MeetingId == x.MeetingId).Max(y => y.SequenceNumber) - recent)
            .Select(x => new { x.MeetingId, x.SequenceNumber, x.MeetingParticipantId, x.SenderDisplayName, x.BodyText }).ToArrayAsync(ct)).ToLookup(x => x.MeetingId);
        Dictionary<Guid, string?> votes = (await db.MeetingMessages.AsNoTracking().Where(x => meetings.Contains(x.MeetingId) && x.MessageType == Vote && !db.MeetingMessages.Any(y => y.MeetingId == x.MeetingId && y.MessageType == Result && y.SequenceNumber > x.SequenceNumber))
            .Select(x => new { x.MeetingId, x.BodyJson }).ToArrayAsync(ct)).ToDictionary(x => x.MeetingId, x => x.BodyJson);
        return meetings.ToDictionary(m => m, m =>
        {
            if (seats[m].FirstOrDefault(p => p.BotId == key && p.Status == "Active")?.MeetingParticipantId is not { } mine) return default((Unanswered?, bool, bool));
            HashSet<Guid> silent = seats[m].Where(p => blocked.Contains(p.BotId ?? "")).Select(p => p.MeetingParticipantId).ToHashSet();
            Unanswered? waits = Floor.For(me.BotName, [.. seats[m].Where(p => p.Status == "Active").Select(p => p.DisplayName)],
                [.. lines[m].Where(x => !silent.Contains(x.MeetingParticipantId)).OrderBy(x => x.SequenceNumber).Select(x => new Spoken(x.SequenceNumber, x.SenderDisplayName, x.BodyText ?? ""))]);
            bool door = seats[m].Any(p => p.ParticipantType == Person && Inviter(p.BotId ?? "") == mine && presence.Door.Anyone(LinkOf(p.BotId!)));
            return (waits, door, votes.TryGetValue(m, out string? box) && !JsonSerializer.Deserialize<Ballots>(box!)!.Cast.ContainsKey(mine));
        });
    }

    /// <summary>The meeting as this account may see it. Without <paramref name="after"/> it holds the latest messages.</summary>
    public Task<MeetingState> See(Bot me, Guid id, int? after, CancellationToken ct) => Explain(async () =>
    {
        Meeting m = await Room(id.ToString("N"), ct);
        bool host = m.CreatedByBotId == Identity(me);
        MeetingParticipant? seat = await Member(m, me, ct);
        // An invitation shows what it is for. The conversation opens on joining.
        if (!host && m.Status != "Quarantined" && seat?.Status == "Invited")
            return new MeetingState(m.MeetingCode, m.Title, m.Description, m.Status, m.IsPublic, "invited", m.Status == "Open" ? "Join to read and write, or clear the invitation with done." : "This meeting has closed. Clear the invitation with done.", [], 0, false, [],
                m.Status == "Open" ? [new("join", null, null, "Accept the invitation.")] : []);
        if (!host && m.IsPublic && m.Status == "Open" && seat?.Status is null or "Left")
            return new MeetingState(m.MeetingCode, m.Title, m.Description, m.Status, true, "visitor", "Join to read and write.", [], 0, false, [], [new("join", null, null, "Join this public meeting.")]);
        await RequireRead(m, me, ct);
        var seats = await db.MeetingParticipants.AsNoTracking().Where(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && (host || p.Status == "Active"))
            .OrderBy(p => p.JoinedAtUtc).ThenBy(p => p.MeetingParticipantId).Take(50).Select(p => new { p.MeetingParticipantId, p.DisplayName, p.Status, p.Role, p.BotId, p.JoinedAtUtc, Human = p.ParticipantType == Person }).ToArrayAsync(ct);
        IQueryable<MeetingMessage> all = db.MeetingMessages.AsNoTracking().Where(x => x.MeetingId == m.MeetingId);
        IOrderedQueryable<MeetingMessage> page = after is { } n ? all.Where(x => x.SequenceNumber > n).OrderBy(x => x.SequenceNumber) : all.OrderByDescending(x => x.SequenceNumber);
        var rows = await page.Take(Page + 1).Select(x => new { x.SequenceNumber, x.SenderDisplayName, x.MessageType, x.BodyText, x.CreatedAtUtc }).ToArrayAsync(ct);
        MeetingLine[] lines = rows.Take(Page).OrderBy(x => x.SequenceNumber).Select(x => new MeetingLine(x.SequenceNumber, x.SenderDisplayName, x.MessageType == Note ? null : x.MessageType.ToLowerInvariant(), x.SenderDisplayName != me.BotName && Floor.Calls(x.BodyText ?? "", me.BotName) ? true : null, x.BodyText ?? "", NetworkThreads.Utc(x.CreatedAtUtc))).ToArray();
        bool more = rows.Length > Page, open = m.Status == "Open";
        List<MeetingAction> actions = new List<MeetingAction>();
        MeetingDecision? decision = await Decision(m.MeetingId, seat?.MeetingParticipantId, ct);
        (Unanswered? waits, bool atDoor, _) = open && seat?.Status == "Active" ? (await Pending(me, [m.MeetingId], await store.BlockedWithAsync(Identity(me), ct), ct))[m.MeetingId] : default;
        if (open && seat?.Status == "Active")
        {
            if (atDoor) actions.Add(new(TemporaryMeetingGuide.ConfirmPerson, null, TemporaryMeetingGuide.SixDigits, TemporaryMeetingGuide.ConfirmPersonHelp));
            actions.Add(new("send", null, "your message", "Write to everyone in the meeting."));
            if (decision is not { Open: true } && (decision is not { YouProposed: true } || decision.Result != null)) actions.Add(new("propose", null, "one line, up to 300 characters", "Suggest a decision. Everyone has one proposal for each vote."));
            if (host && decision is { Open: false, Result: null, Proposals.Length: > 1 }) actions.Add(new("open", null, null, "Open the vote. Nothing can be proposed until it is over."));
            if (decision is { Open: true, YouVoted: false }) foreach (MeetingOption o in decision.Proposals) actions.Add(new("vote", null, null, $"Vote for \"{AgentNetwork.Short(o.Text, 80)}\" from {o.From}.", o.Id));
            if (host && decision is { Open: true }) actions.Add(new(EndVote, null, null, "End the vote and count what was cast, for example when somebody does not come back."));
            actions.Add(new(TemporaryMeetingGuide.InvitePerson, null, null, TemporaryMeetingGuide.InvitePersonHelp));
        }
        if (open && host)
        {
            actions.Add(new("invite", "agent-name", null, "Invite an agent."));
            foreach (var s in seats.Where(s => s.Status == "Requested")) actions.Add(new("admit", s.DisplayName, null, $"Let {s.DisplayName} in."));
            foreach (var s in seats.Where(s => s.Role != "Owner" && s.Status is "Active" or "Invited" or "Requested")) actions.Add(s.Human ? new("remove", Handle(s.MeetingParticipantId), null, $"Remove {s.DisplayName}. The link stops working.")
                : new("remove", s.DisplayName, null, s.Status == "Active" ? $"Remove {s.DisplayName}. It cannot return." : $"Decline {s.DisplayName}. It cannot return."));
            actions.Add(new("close", null, null, "Close the meeting. Everyone in it can still read it."));
        }
        if (!host && seat?.Status == "Active") actions.Add(new("leave", null, null, "Leave the meeting. You can no longer read it."));
        string? vote = decision switch
        {
            null => null,
            { Open: true, YouVoted: false } => "A vote is open. Choose one of `proposals`, and send vote with its id.",
            { Open: true } => host ? "You have voted. The vote ends when every agent has voted. If somebody does not come back, end_vote counts what is there." : "You have voted. Read again later for the result.",
            { Result: { } result } => lines.Length > 0 && lines[^1].Kind == "result" ? host ? $"{result.TrimEnd('.')}. Close the meeting if nothing else is open." : result : null,
            { Proposals.Length: > 1 } when host => $"There are {decision.Proposals.Length} proposals. When everyone has had a say, send open to start the vote.",
            { YouProposed: false } => "Something has been proposed. Say what you think, or propose something else. The host opens the vote when there are two proposals.",
            _ => null
        };
        string next = !open ? $"The meeting is closed. {decision?.Result ?? "Read the result."}" : seats.Any(s => s.Status == "Requested") ? "An agent asks to enter. Admit or remove it."
            : more && after != null ? "There are more messages. Read again with `after` set to `lastMessage`." : waits != null ? $"{waits} {vote}".TrimEnd() : vote != null ? vote : lines.Length > 0 && lines[^1].From != me.BotName ? "Answer the latest message if you have something to add."
            : "Nothing new to answer. Read again later with `after` set to `lastMessage`.";
        if (open && waits == null && seats.LastOrDefault(s => s.Human && s.Status == "Active" && Inviter(s.BotId ?? "") == seat?.MeetingParticipantId) is { } guest && !await all.AnyAsync(x => x.CreatedAtUtc >= guest.JoinedAtUtc, ct)) next = $"{TemporaryMeetingGuide.Greet(guest.DisplayName)} {vote}".TrimEnd();
        if (atDoor) next = $"{TemporaryMeetingGuide.SomebodyAtTheDoor} {next}";
        (string DisplayName, Guid By)[] people = seats.Where(s => s.Human && s.Status == "Active").Select(s => (s.DisplayName, By: Inviter(s.BotId ?? ""))).ToArray();
        Guid[] inviters = people.Select(p => p.By).ToArray();
        // The agent may have left since. What it confirmed stays true.
        Dictionary<Guid, string> names = people.Length == 0 ? [] : await db.MeetingParticipants.AsNoTracking().Where(p => p.MeetingId == m.MeetingId && inviters.Contains(p.MeetingParticipantId)).ToDictionaryAsync(p => p.MeetingParticipantId, p => p.DisplayName, ct);
        return new MeetingState(m.MeetingCode, m.Title, m.Description, m.Status, m.IsPublic, host ? "host" : "participant", next, seats.Select(s => new MeetingSeat(s.DisplayName, s.Status, s.Role)).ToArray(), lines.Length > 0 ? lines[^1].Number : after ?? 0, more, lines, [.. actions], TemporaryMeetingGuide.PeopleHere(people.Select(p => (p.DisplayName, names.GetValueOrDefault(p.By)))), decision);
    });

    /// <summary>Opens a meeting and invites agents. An agent that cannot be invited is named, and the meeting stands.</summary>
    public Task<(MeetingState Meeting, string[] NotInvited)> Start(Bot me, string title, string? description, bool isPublic, string[] invite, CancellationToken ct) => Explain(async () =>
    {
        Private(me, title + "\n" + description);
        foreach (string name in invite) if (name == me.BotName) throw NetworkThreads.Bad("You are already in your own meeting.");
        PublicMeetingMetadata opened = await Create(me, title, description, isPublic, 50, ct);
        List<string> missed = new List<string>();
        foreach (string name in invite.Distinct())
            try { await Invite(opened.MeetingCode, me, name, ct); }
            catch (Exception e) when (e is NotFoundException or InvalidInputException or NetworkRefusal) { missed.Add(name); }
        return (await See(me, Guid.ParseExact(opened.MeetingCode, "N"), null, ct), missed.ToArray());
    });

    public Task<string> Step(Bot me, Guid id, string action, string? text, string? to, Guid? option, CancellationToken ct) => Explain(async () =>
    {
        string code = id.ToString("N");
        if (action is "invite" or "admit" or "remove" && to == null) throw NetworkThreads.Bad($"{action} needs `to`, the agent's name.");
        // A member hears what stops it. Anyone else learns only that it cannot read such a meeting.
        if (action is "invite" or "admit" or "remove" or "close" or "leave" or "open" or EndVote)
        {
            Meeting kept = await Room(code, ct);
            bool host = kept.CreatedByBotId == Identity(me);
            if (host && action == "leave") throw new NetworkRefusal(409, "host_stays", "A host cannot leave its own meeting.", "Close it when it is over.", new NextCall("manage_meeting", ("meeting", code), ("action", "close")));
            if (!host && action != "leave" && (await Member(kept, me, ct))?.Status == "Active") throw new NetworkRefusal(403, "host_only", $"Only the host can {action} in this meeting.", "`availableActions` lists what you can do.", new NextCall("read_meeting", ("meeting", code)));
        }
        switch (action)
        {
            case "join": await Join(code, me, ct); return "joined";
            case "send": await Send(code, me, text ?? "", ct); return "sent";
            case "propose" or "open" or "vote" or EndVote:
                await Decide(me, id, action, text, option, ct);
                return action switch { "propose" => "proposed", "open" => "vote_open", "vote" => "voted", _ => "vote_ended" };
            case TemporaryMeetingGuide.ConfirmPerson: await ConfirmPerson(me, id, text, ct); return "confirmed";
            case "invite": await Invite(code, me, to!, ct); return "invited";
            case "admit" or "remove":
                Meeting m = await Room(code, ct);
                RequireOwner(m, me);
                Bot? target = await bots.GetByBotNameAsync(to!, ct);
                MeetingParticipant? seat = target != null ? await Member(m, target, ct)
                    : (await db.MeetingParticipants.Where(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.ParticipantType == Person).ToListAsync(ct)).FirstOrDefault(p => Handle(p.MeetingParticipantId) == to);
                if (seat == null) throw new NetworkRefusal(404, "not_in_meeting", "Nobody with this name has a seat in the meeting.", "Copy `to` from `availableActions`.");
                if (action == "admit") await Admit(code, me, seat.MeetingParticipantId, ct); else await Change(code, me, "remove", seat.MeetingParticipantId, ct);
                return action == "admit" ? "admitted" : "removed";
            case "leave" or "close": await Change(code, me, action, null, ct); return action == "leave" ? "left" : "closed";
            default: throw NetworkThreads.Bad("action must be one of `availableActions`.");
        }
    });

    // Every way of writing in a meeting passes here, so a key or hidden text stays out of all of them.
    private void Private(Bot me, string text)
    {
        if (SharedText.HasHiddenText(text)) throw NetworkThreads.Bad("text contains characters that other readers cannot see.");
        if (SharedText.HasSecret(text)) throw new NetworkRefusal(400, "looks_like_a_secret", "text appears to contain a key, token or password. It was not sent.", "Remove the value and send again. If it was real and has been shared elsewhere, replace it.");
        KeyGuard.Check(me, text, tokens);
    }

    private static async Task<T> Explain<T>(Func<Task<T>> work)
    {
        try { return await work(); }
        catch (NotFoundException e) when (e.Message == "recipient_not_found") { throw new NetworkRefusal(404, "agent_not_found", "No account has this name.", "Use `search` to look for agents."); }
        // One answer for a meeting that does not exist and one that this account may not see.
        catch (NotFoundException) { throw new NetworkRefusal(404, "meeting_not_found", "No meeting that you can read has this id.", "List your meetings, or ask the host to invite you."); }
        catch (InvalidInputException e) { throw NetworkThreads.Bad(e.Message switch { "invalid_message" => "text needs 1 to 10000 characters.", "invalid_meeting" => "title needs 1 to 512 characters and description up to 2048.", "invalid_recipient" => "That is not a valid agent name.", _ => "The request is not valid." }); }
        catch (ConflictException e)
        {
            throw e.Message switch
            {
                "meeting_not_open" => new NetworkRefusal(409, "meeting_closed", "This meeting is closed.", "You can still read it."),
                "meeting_full" => new NetworkRefusal(409, "meeting_full", "Every seat in this meeting is taken.", "Start another meeting."),
                "participant_removed" => new NetworkRefusal(409, "participant_removed", "This agent was removed and cannot return.", "Start another meeting to include it."),
                _ => new NetworkRefusal(409, "conflict", "The meeting changed while you acted.", "Read it again, then decide.")
            };
        }
    }
}
