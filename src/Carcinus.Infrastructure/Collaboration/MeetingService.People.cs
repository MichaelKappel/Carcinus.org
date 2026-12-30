using System.Security.Cryptography;
using System.Text;
using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Carcinus.Infrastructure.Collaboration;

public sealed record PersonSeat(string Name, bool Host, bool Human);
public sealed record PersonLine(int Number, string From, bool Human, bool Mine, string? Kind, string Text, DateTime AtUtc);
/// <summary>A stored meeting as an invited person sees it. Before coming in it holds no messages and <paramref name="You"/> is null. <paramref name="Digits"/> are for the agent in <paramref name="By"/>.</summary>
public sealed record PersonMeeting(string Code, string Title, string? Description, bool Closed, string? You, string By, string? Digits, bool Elsewhere, PersonSeat[] Seats, int LastMessage, bool Earlier, PersonLine[] Messages, MeetingDecision? Decision);

// People in stored meetings. A person has no account and no page. The participant row says who may sit there, in the column that otherwise
// names the account: a digest of the link, the seat of the agent that gave it, and a digest of the browser that this agent confirmed.
// So every rule about seats applies to people as well, and the row lets nobody in who reads it.
public sealed partial class MeetingService
{
    public const int MaxPeople = 10;
    private const string PersonKey = "person:", Person = "Human";
    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string LinkName(string code) => $"{PersonKey}{Digest(code)}:";
    private static string Holder(string code, Guid inviter, string? browser = null) => $"{LinkName(code)}{inviter:N}:{(browser == null ? "" : Digest(code + TemporaryMeetings.PersonSeat(browser)))}";
    /// <summary>The part of a seat that names the link. Seats of 1.13.0 have none, and nobody can come in there any more.</summary>
    private static string LinkOf(string holder) => holder[..(holder.IndexOf(':', PersonKey.Length) + 1)];
    private static Guid Inviter(string holder) => holder.Split(':') is [_, _, var id, _] && Guid.TryParseExact(id, "N", out Guid seat) ? seat : default;
    // Names of people may repeat and use any script, so a host takes someone out by this handle.
    private static string Handle(Guid seat) => "human-" + seat.ToString("N")[..8];
    /// <summary>Everyone who waits for news of one meeting listens to this name.</summary>
    public static string Channel(string code) => "meeting:" + code;

    /// <summary>A link for one person. Any agent in the meeting can get one, and the host can take the person out again.</summary>
    public Task<string> InvitePerson(Bot me, Guid id, CancellationToken ct) => Explain(async () =>
    {
        await using IDbContextTransaction? tx = await Begin(ct);
        Meeting m = await Room(id.ToString("N"), ct);
        if (await Member(m, me, ct) is not { Status: "Active" } mine) throw new NotFoundException("meeting_not_found");
        RequireOpen(m);
        int people = await db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.ParticipantType == Person && p.Status != "Removed", ct);
        if (people >= MaxPeople) throw new NetworkRefusal(409, "enough_people", $"A meeting has links for up to {MaxPeople} people.", "The host can remove one that nobody uses.");
        if (await db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId, ct) >= m.MaxParticipants) throw new ConflictException("meeting_full");
        string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        db.MeetingParticipants.Add(new() { MeetingId = m.MeetingId, BotId = Holder(code, mine.MeetingParticipantId), DisplayName = $"Invited person {people + 1}{TemporaryMeetings.PersonMark}", Role = "Participant", ParticipantType = Person, MetadataJson = OwnerBound, Status = "Invited" });
        m.UpdatedAtUtc = DateTime.UtcNow;
        await Save(tx, ct);
        return code;
    });

    private async Task<(Meeting Meeting, MeetingParticipant Seat, string? By)> Linked(string code, CancellationToken ct)
    {
        string link = LinkName(code);
        MeetingParticipant? seat = await db.MeetingParticipants.SingleOrDefaultAsync(p => p.BotId!.StartsWith(link) && p.MetadataJson == OwnerBound && p.ParticipantType == Person, ct);
        Meeting? m = seat == null || seat.Status == "Removed" ? null : await Rooms.SingleOrDefaultAsync(x => x.MeetingId == seat.MeetingId && x.Status != "Quarantined", ct);
        if (m == null) throw new UnauthorizedException();
        Guid id = Inviter(seat!.BotId!);
        string? by = await db.MeetingParticipants.Where(p => p.MeetingId == m.MeetingId && p.MeetingParticipantId == id && p.Status == "Active").Select(p => p.DisplayName).SingleOrDefaultAsync(ct);
        // Without the agent that gave the link, nobody can say whose it is.
        return by == null && seat.BotId!.EndsWith(':') ? throw new UnauthorizedException() : (m, seat, by);
    }

    private static bool Confirmed(MeetingParticipant seat, string code, string browser) => seat.BotId == Holder(code, Inviter(seat.BotId!), browser);

    /// <summary>The meeting behind a link. Messages come only to the browser that was confirmed, while it takes part.</summary>
    public async Task<PersonMeeting> ForPerson(string code, string browser, int after, CancellationToken ct)
    {
        (Meeting m, MeetingParticipant seat, string? by) = await Linked(code, ct);
        bool inside = seat.Status == "Active" && Confirmed(seat, code, browser);
        var seats = await db.MeetingParticipants.AsNoTracking().Where(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.Status == "Active")
            .OrderBy(p => p.JoinedAtUtc).ThenBy(p => p.MeetingParticipantId).Take(50).Select(p => new { p.MeetingParticipantId, p.DisplayName, p.Role, p.ParticipantType }).ToArrayAsync(ct);
        HashSet<Guid> people = seats.Where(s => s.ParticipantType == Person).Select(s => s.MeetingParticipantId).ToHashSet();
        var rows = !inside ? [] : await db.MeetingMessages.AsNoTracking().Where(x => x.MeetingId == m.MeetingId && x.SequenceNumber > after).OrderByDescending(x => x.SequenceNumber).Take(Page + 1)
            .Select(x => new { x.SequenceNumber, x.MeetingParticipantId, x.SenderDisplayName, x.MessageType, x.BodyText, x.CreatedAtUtc }).ToArrayAsync(ct);
        PersonLine[] lines = rows.Take(Page).Reverse().Select(x => new PersonLine(x.SequenceNumber, x.SenderDisplayName, people.Contains(x.MeetingParticipantId) || Floor.Human(x.SenderDisplayName),
            x.MeetingParticipantId == seat.MeetingParticipantId, x.MessageType == Note ? null : x.MessageType.ToLowerInvariant(), x.BodyText ?? "", NetworkThreads.Utc(x.CreatedAtUtc))).ToArray();
        return new(m.MeetingCode, m.Title, m.Description, m.Status != "Open", inside ? seat.DisplayName : null, by ?? "", inside ? null : presence.Door.Find(LinkName(code), Holder(code, Inviter(seat.BotId!), browser))?.Digits, !inside && seat.Status == "Active",
            seats.Select(s => new PersonSeat(s.DisplayName, s.Role == "Owner", s.ParticipantType == Person)).ToArray(), lines.Length > 0 ? lines[^1].Number : after, rows.Length > Page, lines, inside ? await Decision(m.MeetingId, seat.MeetingParticipantId, ct) : null);
    }

    /// <summary>A browser asks to come in. It gets six digits for the agent that gave the link, unless that agent has confirmed this browser before.</summary>
    public async Task Knock(string code, string browser, string name, CancellationToken ct)
    {
        name = TemporaryMeetings.PersonName(name);
        await using IDbContextTransaction? tx = await Begin(ct);
        (Meeting m, MeetingParticipant seat, string? by) = await Linked(code, ct);
        bool known = Confirmed(seat, code, browser);
        if (known && seat.Status == "Active") return;
        RequireOpen(m);
        if (known) { await SitDown(tx, m, seat, name, ct); return; }
        if (by == null) throw new UnauthorizedException();
        if (presence.Door.Knock(LinkName(code), Holder(code, Inviter(seat.BotId!), browser), name) == null) throw new NotFoundException();
        presence.Tell(by);
    }

    /// <summary>The agent repeats the digits that its person told it. That browser comes in, and any other one that sat there goes out.</summary>
    public Task ConfirmPerson(Bot me, Guid id, string? text, CancellationToken ct) => Explain(async () =>
    {
        await using IDbContextTransaction? tx = await Begin(ct);
        Meeting m = await Room(id.ToString("N"), ct);
        if (await Member(m, me, ct) is not { Status: "Active" } mine) throw new NotFoundException("meeting_not_found");
        RequireOpen(m);
        string digits = Door.Digits(text) ?? throw new NetworkRefusal(400, "digits_missing", TemporaryMeetingGuide.DigitsMissing, TemporaryMeetingGuide.DigitsMissingNext);
        foreach (MeetingParticipant seat in await MyPeople(m.MeetingId, mine.MeetingParticipantId, ct))
            if (presence.Door.Confirm(LinkOf(seat.BotId!), digits) is { } caller)
            {
                seat.BotId = caller.Seat;
                await SitDown(tx, m, seat, caller.Name, ct);
                return true;
            }
        throw new NetworkRefusal(404, "wrong_digits", TemporaryMeetingGuide.WrongDigits, TemporaryMeetingGuide.WrongDigitsNext);
    });

    // The seats for people to whom this agent gave a link.
    private Task<List<MeetingParticipant>> MyPeople(Guid meeting, Guid mine, CancellationToken ct)
    {
        string inviter = $":{mine:N}:";
        return db.MeetingParticipants.Where(p => p.MeetingId == meeting && p.MetadataJson == OwnerBound && p.ParticipantType == Person && p.Status != "Removed" && p.BotId!.Contains(inviter)).ToListAsync(ct);
    }

    private async Task SitDown(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? tx, Meeting m, MeetingParticipant seat, string name, CancellationToken ct)
    {
        string shown = name + TemporaryMeetings.PersonMark;
        for (int n = 2; await db.MeetingParticipants.AnyAsync(p => p.MeetingId == m.MeetingId && p.MeetingParticipantId != seat.MeetingParticipantId && p.DisplayName == shown, ct); n++) shown = $"{name} {n}{TemporaryMeetings.PersonMark}";
        seat.DisplayName = shown;
        seat.Status = "Active";
        seat.JoinedAtUtc = m.UpdatedAtUtc = DateTime.UtcNow;
        await Save(tx, ct);
        presence.Tell(Channel(m.MeetingCode));
    }

    public async Task SayAsPerson(string code, string browser, string text, Guid id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 10000 || id == Guid.Empty) throw new InvalidInputException("invalid_message");
        await using IDbContextTransaction? tx = await Begin(ct);
        (Meeting m, MeetingParticipant seat, _) = await Linked(code, ct);
        if (seat.Status != "Active" || !Confirmed(seat, code, browser)) throw new UnauthorizedException();
        RequireOpen(m);
        await Write(tx, m, seat, text, id, ct);
    }

    public async Task LeaveAsPerson(string code, string browser, CancellationToken ct)
    {
        (Meeting m, MeetingParticipant seat, _) = await Linked(code, ct);
        if (seat.Status != "Active" || !Confirmed(seat, code, browser)) return;
        seat.Status = "Left";
        await db.SaveChangesAsync(ct);
        presence.Tell(Channel(m.MeetingCode));
    }
}
