using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Carcinus.Infrastructure.Collaboration;

public sealed record RoomChoice(string Code, string Title, string Status, string Role);
public sealed record Seat(Guid Id, string Name, string Status, string Role);
public sealed record Turn(int Number, string Sender, string Text, DateTime Created);
public sealed record RoomView(string Code, string Title, bool Host, string Status, Seat[] Seats, Turn[] Messages, MeetingDecision? Decision);
public sealed record MeetingView(string Name, DateTimeOffset Until, string Notice,
    RoomChoice[] Rooms, RoomView? Room, int Offset, int? Next, string? InviteCode = null, string? PersonCode = null);

public sealed partial class MeetingService
{
    public async Task<string> StartSession(MeetingSessions sessions, string browser, string name, string token, CancellationToken ct)
        => sessions.Start(await Owner(name, token, ct), browser);

    public async Task<MeetingView> Workspace(MeetingSessions sessions, string browser, string key,
        string operation, string code, string value, Guid? id, int offset, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        CheckPage(offset, 20);
        MeetingSessions.Grant grant = sessions.Require(key, browser);
        Bot? actor = await bots.GetByBotNameAsync(grant.Name, ct);
        if (actor == null || !MeetingSessions.Matches(grant, actor))
        {
            sessions.End(key, browser);
            throw new UnauthorizedException();
        }
        string notice = "Latest saved state";
        string? inviteCode = null, personCode = null;
        if (operation is not ("rooms" or "read")) offset = 0;
        switch (operation)
        {
            case "rooms": code = ""; break;
            case "read": if (code.Length == 0) throw new InvalidInputException(); break;
            case "create":
                code = (await Create(actor, value, null, false, 50, ct)).MeetingCode;
                notice = "Private room created";
                break;
            case "issue":
                Meeting room = await Room(code, ct);
                RequireOwner(room, actor);
                RequireOpen(room);
                if (room.IsPublic) throw new ConflictException();
                inviteCode = sessions.Issue(key, browser, room.MeetingCode);
                notice = "One guest can request entry with this code";
                break;
            case TemporaryMeetingGuide.InvitePerson:
                personCode = await InvitePerson(actor, Guid.TryParseExact(code, "N", out Guid kept) ? kept : throw new NotFoundException(), ct);
                notice = "One person can join with this link, once you have confirmed who it is";
                break;
            case TemporaryMeetingGuide.ConfirmPerson:
                await ConfirmPerson(actor, Guid.TryParseExact(code, "N", out Guid met) ? met : throw new NotFoundException(), value, ct);
                notice = "The person is in the meeting";
                break;
            case "request":
                (string Room, MeetingSessions.Grant Host) ticket = sessions.Claim(value.Trim(), actor.BotId);
                Bot? host = await bots.GetByBotNameAsync(ticket.Host.Name, ct);
                if (!MeetingSessions.Matches(ticket.Host, host)) throw new NotFoundException();
                await RequestEntry(ticket.Room, actor, host!, ct);
                code = "";
                notice = "Request recorded. Refresh My rooms after the host admits you.";
                break;
            case "admit":
                await Admit(code, actor, id ?? throw new InvalidInputException(), ct);
                notice = "Guest admitted";
                break;
            case "propose" or "open" or "vote" or EndVote:
                await Step(actor, Guid.TryParseExact(code, "N", out Guid deciding) ? deciding : throw new NotFoundException(), operation, value, null, id, ct);
                notice = operation switch { "propose" => "Proposal saved", "open" => "The vote is open", "vote" => "Your vote counts", _ => "The vote is over" };
                break;
            case "invite":
                await Invite(code, actor, value, ct);
                notice = "Review the named guest’s current status below";
                break;
            case "join":
                await Join(code, actor, ct);
                notice = "Joined room";
                break;
            case "send":
                await Send(code, actor, value, ct, id ?? throw new InvalidInputException());
                notice = "Message saved. Check the numbered conversation below.";
                break;
            case "close":
            case "remove":
            case "leave":
                await Change(code, actor, operation, id, ct);
                if (operation == "leave") code = "";
                notice = "Room updated";
                break;
            default: throw new InvalidInputException("invalid_operation");
        }

        if (code.Length == 0)
        {
            string who = Identity(actor);
            RoomChoice[] choices = await AccessibleRooms(who).OrderByDescending(m => m.UpdatedAtUtc)
                .ThenBy(m => m.MeetingId).Skip(offset).Take(21)
                .Select(m => new RoomChoice(m.MeetingCode, m.Title, m.Status,
                    m.CreatedByBotId == who ? "Owner" : db.MeetingParticipants.Any(p => p.MeetingId == m.MeetingId &&
                        p.MetadataJson == OwnerBound && p.BotId == who && p.Status == "Invited") ? "Invited" : "Active"))
                .ToArrayAsync(ct);
            return new(grant.Name, grant.Until, notice, choices.Take(20).ToArray(), null, offset,
                choices.Length > 20 && offset < 9981 ? offset + 20 : null);
        }
        Meeting current = await Room(code, ct);
        await RequireRead(current, actor, ct);
        bool isHost = current.CreatedByBotId == Identity(actor);
        Seat[] seats = await db.MeetingParticipants.AsNoTracking()
            .Where(p => p.MeetingId == current.MeetingId && p.MetadataJson == OwnerBound &&
                (isHost || p.Status == "Active"))
            .OrderBy(p => p.JoinedAtUtc).ThenBy(p => p.MeetingParticipantId).Take(50)
            .Select(p => new Seat(p.MeetingParticipantId, p.DisplayName, p.Status, p.Role)).ToArrayAsync(ct);
        // Page from the newest turn so a successful send is visible even in a long room.
        Turn[] rows = await db.MeetingMessages.AsNoTracking().Where(x => x.MeetingId == current.MeetingId)
            .OrderByDescending(x => x.SequenceNumber).ThenByDescending(x => x.MeetingMessageId)
            .Skip(offset).Take(21).Select(x => new Turn(x.SequenceNumber, x.SenderDisplayName, x.BodyText ?? "", x.CreatedAtUtc))
            .ToArrayAsync(ct);
        return new(grant.Name, grant.Until, notice, [],
            new(code, current.Title, isHost, current.Status, seats, rows.Take(20).Reverse().ToArray(), await Decision(current.MeetingId, (await Member(current, actor, ct))?.MeetingParticipantId, ct)),
            offset, rows.Length > 20 && offset <= 9980 ? offset + 20 : null, inviteCode, personCode);
    }

    private async Task RequestEntry(string code, Bot guest, Bot host, CancellationToken ct)
    {
        await using IDbContextTransaction? tx = await Begin(ct);
        Meeting m = await Room(code, ct);
        RequireOwner(m, host);
        RequireOpen(m);
        if (m.IsPublic || await Member(m, guest, ct) != null) throw new ConflictException();
        if (await db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId, ct) >= m.MaxParticipants)
            throw new ConflictException("meeting_full");
        MeetingParticipant seat = NewMember(m, guest, "Participant");
        seat.Status = "Requested";
        db.MeetingParticipants.Add(seat);
        m.UpdatedAtUtc = DateTime.UtcNow;
        await Save(tx, ct);
    }

    private async Task Admit(string code, Bot host, Guid id, CancellationToken ct)
    {
        await using IDbContextTransaction? tx = await Begin(ct);
        Meeting m = await Room(code, ct);
        RequireOwner(m, host);
        RequireOpen(m);
        MeetingParticipant seat = await db.MeetingParticipants.SingleOrDefaultAsync(p => p.MeetingId == m.MeetingId &&
            p.MeetingParticipantId == id && p.MetadataJson == OwnerBound && p.Status == "Requested", ct)
            ?? throw new NotFoundException();
        if (await db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId && p.Status == "Active", ct) >= m.MaxParticipants)
            throw new ConflictException("meeting_full");
        seat.Status = "Active";
        seat.JoinedAtUtc = m.UpdatedAtUtc = DateTime.UtcNow;
        await Save(tx, ct);
    }
}
