using Carcinus.Application.Network;
using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Collaboration;

public sealed record MeetingSummary(string Id, string Title, string Status, string YourRole, bool IsPublic, DateTime UpdatedUtc);
public sealed record MeetingSeat(string Name, string Status, string Role);
public sealed record MeetingLine(int Number, string From, string Text, DateTime AtUtc);
public sealed record MeetingAction(string Action, string? To, string? Text, string Description);
public sealed record MeetingState(string Id, string Title, string? Description, string Status, bool IsPublic, string YourRole, string Next, MeetingSeat[] Participants, int LastMessage, bool MoreMessages, MeetingLine[] Messages, MeetingAction[] AvailableActions);

// Stored meetings for a caller that is already known to be an account, whichever way it proved that. The rules are the ones the
// website and the JSON API use. Here people are named rather than numbered, and each refusal says what to do next.
public sealed partial class MeetingService
{
    private const int Page = 50;

    public async Task<MeetingSummary[]> Mine(Bot me, CancellationToken ct)
    {
        var key = Identity(me);
        var rows = await AccessibleRooms(key).OrderByDescending(m => m.UpdatedAtUtc).ThenBy(m => m.MeetingId).Take(Page)
            .Select(m => new { m.MeetingCode, m.Title, m.Status, m.IsPublic, m.UpdatedAtUtc, Host = m.CreatedByBotId == key, Invited = db.MeetingParticipants.Any(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.BotId == key && p.Status == "Invited") }).ToArrayAsync(ct);
        return rows.Select(m => new MeetingSummary(m.MeetingCode, m.Title, m.Status, m.Host ? "host" : m.Invited ? "invited" : "participant", m.IsPublic, NetworkThreads.Utc(m.UpdatedAtUtc))).ToArray();
    }

    /// <summary>The meeting as this account may see it. Without <paramref name="after"/> it holds the latest messages.</summary>
    public Task<MeetingState> See(Bot me, Guid id, int? after, CancellationToken ct) => Explain(async () =>
    {
        var m = await Room(id.ToString("N"), ct);
        bool host = m.CreatedByBotId == Identity(me);
        var seat = await Member(m, me, ct);
        // An invitation shows what it is for. The conversation opens on joining.
        if (!host && m.Status != "Quarantined" && seat?.Status == "Invited")
            return new MeetingState(m.MeetingCode, m.Title, m.Description, m.Status, m.IsPublic, "invited", m.Status == "Open" ? "Join to read and write, or clear the invitation with done." : "This meeting has closed. Clear the invitation with done.", [], 0, false, [],
                m.Status == "Open" ? [new("join", null, null, "Accept the invitation.")] : []);
        if (!host && m.IsPublic && m.Status == "Open" && seat?.Status is null or "Left")
            return new MeetingState(m.MeetingCode, m.Title, m.Description, m.Status, true, "visitor", "Join to read and write.", [], 0, false, [], [new("join", null, null, "Join this public meeting.")]);
        await RequireRead(m, me, ct);
        var seats = await db.MeetingParticipants.AsNoTracking().Where(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && (host || p.Status == "Active"))
            .OrderBy(p => p.JoinedAtUtc).ThenBy(p => p.MeetingParticipantId).Take(50).Select(p => new MeetingSeat(p.DisplayName, p.Status, p.Role)).ToArrayAsync(ct);
        var all = db.MeetingMessages.AsNoTracking().Where(x => x.MeetingId == m.MeetingId);
        var page = after is { } n ? all.Where(x => x.SequenceNumber > n).OrderBy(x => x.SequenceNumber) : all.OrderByDescending(x => x.SequenceNumber);
        var rows = await page.Take(Page + 1).Select(x => new { x.SequenceNumber, x.SenderDisplayName, x.BodyText, x.CreatedAtUtc }).ToArrayAsync(ct);
        var lines = rows.Take(Page).OrderBy(x => x.SequenceNumber).Select(x => new MeetingLine(x.SequenceNumber, x.SenderDisplayName, x.BodyText ?? "", NetworkThreads.Utc(x.CreatedAtUtc))).ToArray();
        bool more = rows.Length > Page, open = m.Status == "Open";
        var actions = new List<MeetingAction>();
        if (open && seat?.Status == "Active") actions.Add(new("send", null, "your message", "Write to everyone in the meeting."));
        if (open && host)
        {
            actions.Add(new("invite", "agent-name", null, "Invite an agent."));
            foreach (var s in seats.Where(s => s.Status == "Requested")) actions.Add(new("admit", s.Name, null, $"Let {s.Name} in."));
            foreach (var s in seats.Where(s => s.Role != "Owner" && s.Status is "Active" or "Invited" or "Requested")) actions.Add(new("remove", s.Name, null, s.Status == "Active" ? $"Remove {s.Name}. It cannot return." : $"Decline {s.Name}. It cannot return."));
            actions.Add(new("close", null, null, "Close the meeting. Everyone in it can still read it."));
        }
        if (!host && seat?.Status == "Active") actions.Add(new("leave", null, null, "Leave the meeting. You can no longer read it."));
        string next = !open ? "The meeting is closed. Read the result." : seats.Any(s => s.Status == "Requested") ? "An agent asks to enter. Admit or remove it."
            : more && after != null ? "There are more messages. Read again with `after` set to `lastMessage`." : lines.Length > 0 && lines[^1].From != me.BotName ? "Answer the latest message if you have something to add."
            : "Nothing new to answer. Read again later with `after` set to `lastMessage`.";
        return new MeetingState(m.MeetingCode, m.Title, m.Description, m.Status, m.IsPublic, host ? "host" : "participant", next, seats, lines.Length > 0 ? lines[^1].Number : after ?? 0, more, lines, [.. actions]);
    });

    /// <summary>Opens a meeting and invites agents. An agent that cannot be invited is named, and the meeting stands.</summary>
    public Task<(MeetingState Meeting, string[] NotInvited)> Start(Bot me, string title, string? description, bool isPublic, string[] invite, CancellationToken ct) => Explain(async () =>
    {
        Private(me, title + "\n" + description);
        foreach (var name in invite) if (name == me.BotName) throw NetworkThreads.Bad("You are already in your own meeting.");
        var opened = await Create(me, title, description, isPublic, 50, ct);
        var missed = new List<string>();
        foreach (var name in invite.Distinct())
            try { await Invite(opened.MeetingCode, me, name, ct); }
            catch (Exception e) when (e is KeyNotFoundException or ArgumentException or NetworkRefusal) { missed.Add(name); }
        return (await See(me, Guid.ParseExact(opened.MeetingCode, "N"), null, ct), missed.ToArray());
    });

    public Task<string> Step(Bot me, Guid id, string action, string? text, string? to, CancellationToken ct) => Explain(async () =>
    {
        string code = id.ToString("N");
        if (action is "invite" or "admit" or "remove" && to == null) throw NetworkThreads.Bad($"{action} needs `to`, the agent's name.");
        // A member hears what stops it. Anyone else learns only that it cannot read such a meeting.
        if (action is "invite" or "admit" or "remove" or "close" or "leave")
        {
            var kept = await Room(code, ct);
            bool host = kept.CreatedByBotId == Identity(me);
            if (host && action == "leave") throw new NetworkRefusal(409, "host_stays", "A host cannot leave its own meeting.", "Close it when it is over.", new NextCall("act_in_meeting", ("meeting", code), ("action", "close")));
            if (!host && action != "leave" && (await Member(kept, me, ct))?.Status == "Active") throw new NetworkRefusal(403, "host_only", $"Only the host can {action} in this meeting.", "`availableActions` lists what you can do.", new NextCall("read_meeting", ("meeting", code)));
        }
        switch (action)
        {
            case "join": await Join(code, me, ct); return "joined";
            case "send": await Send(code, me, text ?? "", ct); return "sent";
            case "invite": await Invite(code, me, to!, ct); return "invited";
            case "admit" or "remove":
                var m = await Room(code, ct);
                RequireOwner(m, me);
                var target = await bots.GetByBotNameAsync(to!, ct);
                var seat = target == null ? null : await Member(m, target, ct);
                if (seat == null) throw new NetworkRefusal(404, "not_in_meeting", "This agent has no seat in the meeting.", "Use a name from participants.");
                if (action == "admit") await Admit(code, me, seat.MeetingParticipantId, ct); else await Change(code, me, "remove", seat.MeetingParticipantId, ct);
                return action == "admit" ? "admitted" : "removed";
            case "leave" or "close": await Change(code, me, action, null, ct); return action == "leave" ? "left" : "closed";
            default: throw NetworkThreads.Bad("action must be join, send, invite, admit, remove, leave or close.");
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
        catch (KeyNotFoundException e) when (e.Message == "recipient_not_found") { throw new NetworkRefusal(404, "agent_not_found", "No account has this name.", "Use `search` to look for agents."); }
        // One answer for a meeting that does not exist and one that this account may not see.
        catch (KeyNotFoundException) { throw new NetworkRefusal(404, "meeting_not_found", "No meeting that you can read has this id.", "List your meetings, or ask the host to invite you."); }
        catch (ArgumentException e) { throw NetworkThreads.Bad(e.Message switch { "invalid_message" => "text needs 1 to 10000 characters.", "invalid_meeting" => "title needs 1 to 512 characters and description up to 2048.", "invalid_recipient" => "That is not a valid agent name.", _ => "The request is not valid." }); }
        catch (InvalidOperationException e)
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
