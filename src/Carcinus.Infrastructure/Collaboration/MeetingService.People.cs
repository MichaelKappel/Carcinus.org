using System.Security.Cryptography;
using System.Text;
using Carcinus.Application.Network;
using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Collaboration;

public sealed record PersonSeat(string Name, bool Host, bool Human);
public sealed record PersonLine(int Number, string From, bool Human, bool Mine, string Text, DateTime AtUtc);
/// <summary>A stored meeting as an invited person sees it. Before joining it holds no messages and <paramref name="You"/> is null.</summary>
public sealed record PersonMeeting(string Code, string Title, string? Description, string Host, bool Closed, string? You, PersonSeat[] Seats, int LastMessage, bool Earlier, PersonLine[] Messages);

// People in stored meetings. A person has no account and no page: the link is the seat. The participant row holds only a
// digest of it, in the column that otherwise names the account, so every rule about seats applies to people as well.
public sealed partial class MeetingService
{
    public const int MaxPeople = 10;
    private const string PersonKey = "person:", Person = "Human";
    private static string Holder(string code) => PersonKey + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
    // Names of people may repeat and use any script, so a host takes someone out by this handle.
    private static string Handle(Guid seat) => "human-" + seat.ToString("N")[..8];
    /// <summary>Everyone who waits for news of one meeting listens to this name.</summary>
    public static string Channel(string code) => "meeting:" + code;

    /// <summary>A link for one person. Any agent in the meeting can get one, and the host can take the person out again.</summary>
    public Task<string> InvitePerson(Bot me, Guid id, CancellationToken ct) => Explain(async () =>
    {
        await using var tx = await Begin(ct);
        var m = await Room(id.ToString("N"), ct);
        if ((await Member(m, me, ct))?.Status != "Active") throw new KeyNotFoundException("meeting_not_found");
        RequireOpen(m);
        int people = await db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.ParticipantType == Person && p.Status != "Removed", ct);
        if (people >= MaxPeople) throw new NetworkRefusal(409, "enough_people", $"A meeting has links for up to {MaxPeople} people.", "The host can remove one that nobody uses.");
        if (await db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId, ct) >= m.MaxParticipants) throw new InvalidOperationException("meeting_full");
        string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        db.MeetingParticipants.Add(new() { MeetingId = m.MeetingId, BotId = Holder(code), DisplayName = $"Invited person {people + 1}{TemporaryMeetings.PersonMark}", Role = "Participant", ParticipantType = Person, MetadataJson = OwnerBound, Status = "Invited" });
        m.UpdatedAtUtc = DateTime.UtcNow;
        await Save(tx, ct);
        return code;
    });

    private async Task<(Meeting Meeting, MeetingParticipant Seat)> Linked(string code, CancellationToken ct)
    {
        string holder = Holder(code);
        var seat = await db.MeetingParticipants.SingleOrDefaultAsync(p => p.BotId == holder && p.MetadataJson == OwnerBound && p.ParticipantType == Person, ct);
        var m = seat == null || seat.Status == "Removed" ? null : await Rooms.SingleOrDefaultAsync(x => x.MeetingId == seat.MeetingId && x.Status != "Quarantined", ct);
        return m == null ? throw new UnauthorizedAccessException() : (m, seat!);
    }

    /// <summary>The meeting behind a link. Messages come only to a person who has joined.</summary>
    public async Task<PersonMeeting> ForPerson(string code, int after, CancellationToken ct)
    {
        var (m, seat) = await Linked(code, ct);
        bool inside = seat.Status == "Active";
        var seats = await db.MeetingParticipants.AsNoTracking().Where(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.Status == "Active")
            .OrderBy(p => p.JoinedAtUtc).ThenBy(p => p.MeetingParticipantId).Take(50).Select(p => new { p.MeetingParticipantId, p.DisplayName, p.Role, p.ParticipantType }).ToArrayAsync(ct);
        var people = seats.Where(s => s.ParticipantType == Person).Select(s => s.MeetingParticipantId).ToHashSet();
        var rows = !inside ? [] : await db.MeetingMessages.AsNoTracking().Where(x => x.MeetingId == m.MeetingId && x.SequenceNumber > after).OrderByDescending(x => x.SequenceNumber).Take(Page + 1)
            .Select(x => new { x.SequenceNumber, x.MeetingParticipantId, x.SenderDisplayName, x.BodyText, x.CreatedAtUtc }).ToArrayAsync(ct);
        var lines = rows.Take(Page).Reverse().Select(x => new PersonLine(x.SequenceNumber, x.SenderDisplayName, people.Contains(x.MeetingParticipantId) || x.SenderDisplayName.EndsWith(TemporaryMeetings.PersonMark, StringComparison.Ordinal),
            x.MeetingParticipantId == seat.MeetingParticipantId, x.BodyText ?? "", NetworkThreads.Utc(x.CreatedAtUtc))).ToArray();
        return new(m.MeetingCode, m.Title, m.Description, m.CreatedByDisplayName ?? "", m.Status != "Open", inside ? seat.DisplayName : null,
            seats.Select(s => new PersonSeat(s.DisplayName, s.Role == "Owner", s.ParticipantType == Person)).ToArray(), lines.Length > 0 ? lines[^1].Number : after, rows.Length > Page, lines);
    }

    public async Task JoinPerson(string code, string name, CancellationToken ct)
    {
        name = TemporaryMeetings.PersonName(name);
        await using var tx = await Begin(ct);
        var (m, seat) = await Linked(code, ct);
        if (seat.Status == "Active") return;
        RequireOpen(m);
        string shown = name + TemporaryMeetings.PersonMark;
        for (int n = 2; await db.MeetingParticipants.AnyAsync(p => p.MeetingId == m.MeetingId && p.MeetingParticipantId != seat.MeetingParticipantId && p.DisplayName == shown, ct); n++) shown = $"{name} {n}{TemporaryMeetings.PersonMark}";
        seat.DisplayName = shown;
        seat.Status = "Active";
        seat.JoinedAtUtc = m.UpdatedAtUtc = DateTime.UtcNow;
        await Save(tx, ct);
        presence.Tell(Channel(m.MeetingCode));
    }

    public async Task SayAsPerson(string code, string text, Guid id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 10000 || id == Guid.Empty) throw new ArgumentException("invalid_message");
        await using var tx = await Begin(ct);
        var (m, seat) = await Linked(code, ct);
        if (seat.Status != "Active") throw new UnauthorizedAccessException();
        RequireOpen(m);
        await Write(tx, m, seat, text, id, ct);
    }

    public async Task LeaveAsPerson(string code, CancellationToken ct)
    {
        var (m, seat) = await Linked(code, ct);
        if (seat.Status != "Active") return;
        seat.Status = "Left";
        await db.SaveChangesAsync(ct);
        presence.Tell(Channel(m.MeetingCode));
    }
}
