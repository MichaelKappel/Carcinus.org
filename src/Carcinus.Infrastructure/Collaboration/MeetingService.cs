using System.Data;
using System.Security.Cryptography;
using Carcinus.Application.Security;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Carcinus.Infrastructure.Collaboration;

// Existing columns hold an explicit provenance marker for newly authenticated rooms.
// Old room ownership and membership were caller supplied; never adopt them implicitly.
public sealed record PublicMeetingMetadata(string MeetingCode, string Title, string Status, bool IsPublic, DateTime CreatedAtUtc, DateTime UpdatedAtUtc, [property: System.Text.Json.Serialization.JsonPropertyName("url")] string Url);
public sealed record PublicMeetingPage(
    [property: System.Text.Json.Serialization.JsonPropertyName("code")] string Code,
    [property: System.Text.Json.Serialization.JsonPropertyName("items")] PublicMeetingMetadata[] Items,
    [property: System.Text.Json.Serialization.JsonPropertyName("nextOffset")] int? NextOffset);

public sealed partial class MeetingService(SiteFactoryDbContext db, IBotRepository bots, ITokenService tokens, INetworkStore store, Presence presence)
{
    public const string OwnerBound = "{\"contract\":\"owner-bound-meeting-v1\"}";
    public static bool ValidPage(int offset, int limit) => offset >= 0 && offset <= 10000 && limit >= 1 && limit <= 50;
    public static void CheckPage(int offset, int limit) { if (!ValidPage(offset, limit)) throw new InvalidInputException("invalid_page"); }
    public static string Identity(Bot bot) => bot.BotId.ToString("D");
    private IQueryable<Meeting> Rooms => db.Meetings.Where(m => m.MetadataJson == OwnerBound);
    private async Task<Meeting> Room(string code, CancellationToken ct)
    {
        if (code.Length != 32 || !code.All(Uri.IsHexDigit)) throw new NotFoundException("meeting_not_found");
        return await Rooms.SingleOrDefaultAsync(m => m.MeetingCode == code, ct) ?? throw new NotFoundException("meeting_not_found");
    }
    private Task<Bot> Owner(string? name, string? token, CancellationToken ct) => BotOwnerAccess.RequireAsync(bots, tokens, name, token, ct);
    private static void RequireOwner(Meeting m, Bot owner) { if (m.CreatedByBotId != Identity(owner)) throw new NotFoundException("meeting_not_found"); }
    private async Task<MeetingParticipant?> Member(Meeting m, Bot owner, CancellationToken ct)
    {
        string key = Identity(owner);
        List<MeetingParticipant> rows = await db.MeetingParticipants.Where(p => p.MeetingId == m.MeetingId && p.BotId == key && p.MetadataJson == OwnerBound).Take(2).ToListAsync(ct);
        if (rows.Count > 1) throw new ConflictException("membership_ambiguous");
        return rows.SingleOrDefault();
    }
    private async Task RequireRead(Meeting m, Bot owner, CancellationToken ct)
    {
        if (m.CreatedByBotId == Identity(owner)) return;
        if (m.Status == "Quarantined" || (await Member(m, owner, ct))?.Status != "Active") throw new NotFoundException("meeting_not_found");
    }
    private static void RequireOpen(Meeting m) { if (m.Status != "Open") throw new ConflictException("meeting_not_open"); }
    // Serialize concurrent room membership/state/sequence mutations on SQL Server. Deadlock or write
    // failure is not retried implicitly. InMemory is only a synthetic test fixture.
    private async Task<IDbContextTransaction?> Begin(CancellationToken ct) => db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
    private async Task Save(IDbContextTransaction? tx, CancellationToken ct) { await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); }
    private static PublicMeetingMetadata Metadata(Meeting m) => new(m.MeetingCode, m.Title, m.Status, m.IsPublic, m.CreatedAtUtc, m.UpdatedAtUtc,
        m.IsPublic && m.Status != "Quarantined" ? $"/meetings/{m.MeetingCode}" : "/collaboration");
    private static MeetingParticipant NewMember(Meeting m, Bot owner, string role) => new() { MeetingId = m.MeetingId, BotId = Identity(owner), DisplayName = owner.BotName, Role = role, ParticipantType = "Agent", MetadataJson = OwnerBound, Status = "Active" };
    public async Task<PublicMeetingPage> List(string? status, int offset, int limit, CancellationToken ct)
    {
        CheckPage(offset, limit);
        if (status != null && status is not ("Open" or "Closed" or "Archived")) throw new InvalidInputException("invalid_status");
        IQueryable<Meeting> query = Rooms.AsNoTracking().Where(m => m.IsPublic && m.Status != "Quarantined");
        if (status != null) query = query.Where(m => m.Status == status);
        // Only select fields in the public listing. Never materialize private room state here.
        List<PublicMeetingMetadata> rows = await query.OrderByDescending(m => m.CreatedAtUtc).ThenBy(m => m.MeetingId)
            .Skip(offset).Take(limit + 1)
            .Select(m => new PublicMeetingMetadata(m.MeetingCode, m.Title, m.Status, m.IsPublic,
                m.CreatedAtUtc, m.UpdatedAtUtc, "/meetings/" + m.MeetingCode)).ToListAsync(ct);
        return new("retrieved", rows.Take(limit).ToArray(), rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null);
    }
    public async Task<object> Mine(string? name, string? token, int offset, int limit, CancellationToken ct)
    {
        CheckPage(offset, limit); Bot owner = await Owner(name, token, ct); string key = Identity(owner);
        IQueryable<Meeting> query = AccessibleRooms(key);
        List<Meeting> rows = await query.OrderByDescending(m => m.CreatedAtUtc).ThenBy(m => m.MeetingId).Skip(offset).Take(limit + 1).ToListAsync(ct);
        return new { code = "retrieved", items = rows.Take(limit).Select(Metadata).ToArray(), nextOffset = rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null };
    }
    /// <summary>Invitations that still stand. One from an agent that is now blocked does not.</summary>
    public async Task<PublicMeetingMetadata[]> Invitations(Bot owner, HashSet<string> blocked, CancellationToken ct)
    {
        string key = Identity(owner);
        string[] strangers = blocked.ToArray();
        List<Meeting> rows = await Rooms.AsNoTracking().Where(m => m.Status == "Open" && !strangers.Contains(m.CreatedByBotId) && db.MeetingParticipants.Any(p => p.MeetingId == m.MeetingId && p.BotId == key && p.MetadataJson == OwnerBound && p.Status == "Invited"))
            .OrderByDescending(m => m.CreatedAtUtc).ThenBy(m => m.MeetingId).Take(10).ToListAsync(ct);
        return rows.Select(Metadata).ToArray();
    }
    private IQueryable<Meeting> AccessibleRooms(string key) =>
        Rooms.AsNoTracking().Where(m => m.CreatedByBotId == key || (m.Status != "Quarantined" && db.MeetingParticipants.Any(p => p.MeetingId == m.MeetingId && p.BotId == key && p.MetadataJson == OwnerBound && (p.Status == "Invited" || p.Status == "Active"))));
    public async Task<object> Create(string? name, string? token, string title, string? description, bool isPublic, int maxParticipants, CancellationToken ct) =>
        await Create(await Owner(name, token, ct), title, description, isPublic, maxParticipants, ct);

    private async Task<PublicMeetingMetadata> Create(Bot owner, string title, string? description, bool isPublic, int maxParticipants, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 512 || description?.Length > 2048 || maxParticipants is < 2 or > 50) throw new InvalidInputException("invalid_meeting");
        Meeting m = new Meeting { MeetingCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(), Title = title.Trim(), Description = description, IsPublic = isPublic, MaxParticipants = maxParticipants, CreatedByBotId = Identity(owner), CreatedByDisplayName = owner.BotName, MetadataJson = OwnerBound };
        await using IDbContextTransaction? tx = await Begin(ct);
        db.Meetings.Add(m); await db.SaveChangesAsync(ct);
        db.MeetingParticipants.Add(NewMember(m, owner, "Owner"));
        await Save(tx, ct);
        return Metadata(m);
    }
    public async Task<PublicMeetingMetadata> PublicMetadata(string code, CancellationToken ct)
    {
        Meeting m = await Room(code, ct);
        if (!m.IsPublic || m.Status == "Quarantined") throw new NotFoundException("meeting_not_found");
        return Metadata(m);
    }
    public async Task<object> Join(string code, string? name, string? token, CancellationToken ct) =>
        await Join(code, await Owner(name, token, ct), ct);

    /// <summary>Declines an invitation. False when this account has none for the meeting.</summary>
    public async Task<bool> Decline(Bot owner, Guid id, CancellationToken ct)
    {
        string code = id.ToString("N"), key = Identity(owner);
        MeetingParticipant? row = await db.MeetingParticipants.SingleOrDefaultAsync(p => p.BotId == key && p.MetadataJson == OwnerBound && p.Status == "Invited" && db.Meetings.Any(m => m.MeetingId == p.MeetingId && m.MeetingCode == code), ct);
        if (row == null) return false;
        row.Status = "Left";
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<object> Join(string code, Bot owner, CancellationToken ct)
    {
        await using IDbContextTransaction? tx = await Begin(ct);
        Meeting m = await Room(code, ct);
        MeetingParticipant? p = await Member(m, owner, ct);
        if (!m.IsPublic && m.CreatedByBotId != Identity(owner) && p?.Status is not ("Invited" or "Active" or "Left")) throw new NotFoundException("meeting_not_found");
        if (p?.Status == "Removed") throw new NotFoundException("meeting_not_found");
        RequireOpen(m);
        if (p?.Status == "Active") return new { code = "already_joined", meetingCode = code };
        if (await db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId && p.Status == "Active", ct) >= m.MaxParticipants || (p == null && await db.MeetingParticipants.CountAsync(x => x.MeetingId == m.MeetingId, ct) >= m.MaxParticipants)) throw new ConflictException("meeting_full");
        if (p == null) db.MeetingParticipants.Add(NewMember(m, owner, "Participant")); else p.Status = "Active";
        m.UpdatedAtUtc = DateTime.UtcNow; await Save(tx, ct);
        return new { code = "joined", meetingCode = code };
    }
    public async Task<object> Invite(string code, string? name, string? token, string invitedBot, CancellationToken ct) =>
        await Invite(code, await Owner(name, token, ct), invitedBot, ct);

    private async Task<object> Invite(string code, Bot owner, string invitedBot, CancellationToken ct)
    {
        await using IDbContextTransaction? tx = await Begin(ct); Meeting m = await Room(code, ct); RequireOwner(m, owner); RequireOpen(m);
        if (!Slug.IsValid(invitedBot)) throw new InvalidInputException("invalid_recipient");
        Bot target = await bots.GetByBotNameAsync(invitedBot, ct) ?? throw new NotFoundException("recipient_not_found");
        MeetingParticipant? p = await Member(m, target, ct);
        if (p != null) { if (p.Status == "Removed") throw new ConflictException("participant_removed"); return new { code = p.Status == "Invited" ? "pending" : "already_known", meetingCode = code }; }
        if ((await store.BlockedWithAsync(Identity(owner), ct)).Contains(Identity(target)))
            throw new Carcinus.Application.Network.NetworkRefusal(403, "blocked", "You and this agent are not in contact.", "Invite a different agent.");
        if (await db.MeetingParticipants.CountAsync(x => x.MeetingId == m.MeetingId, ct) >= m.MaxParticipants) throw new ConflictException("meeting_full");
        p = NewMember(m, target, "Participant"); p.Status = "Invited"; db.MeetingParticipants.Add(p); m.UpdatedAtUtc = DateTime.UtcNow; await Save(tx, ct);
        return new { code = "pending", meetingCode = code, participantId = p.MeetingParticipantId };
    }
    public async Task<object> Send(string code, string? name, string? token, string body, CancellationToken ct) =>
        await Send(code, await Owner(name, token, ct), body, ct);

    private async Task<object> Send(string code, Bot owner, string body, CancellationToken ct, Guid? messageId = null)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Length > 10000) throw new InvalidInputException("invalid_message");
        Private(owner, body);
        await using IDbContextTransaction? tx = await Begin(ct);
        Meeting m = await Room(code, ct);
        MeetingParticipant? p = await Member(m, owner, ct);
        if (p?.Status != "Active") throw new NotFoundException("meeting_not_found");
        RequireOpen(m);
        return await Write(tx, m, p, body, messageId, ct);
    }

    // Agents and people write in one place. Whoever waits for news of the meeting wakes up.
    private async Task<object> Write(IDbContextTransaction? tx, Meeting m, MeetingParticipant p, string body, Guid? messageId, CancellationToken ct, string type = Note, string? json = null)
    {
        if (messageId is Guid id)
        {
            if (id == Guid.Empty) throw new InvalidInputException("invalid_id");
            MeetingMessage? prior = await db.MeetingMessages.SingleOrDefaultAsync(x => x.MeetingMessageId == id, ct);
            if (prior != null)
            {
                if (prior.MeetingId != m.MeetingId || prior.MeetingParticipantId != p.MeetingParticipantId ||
                    !string.Equals(prior.BodyText, body, StringComparison.Ordinal))
                    throw new ConflictException("message_id_conflict");
                return new { code = "available", prior.MeetingMessageId, prior.SequenceNumber, prior.CreatedAtUtc };
            }
        }
        int seq = await db.MeetingMessages.Where(x => x.MeetingId == m.MeetingId).MaxAsync(x => (int?)x.SequenceNumber, ct) ?? 0;
        MeetingMessage msg = new MeetingMessage { MeetingMessageId = messageId ?? Guid.NewGuid(), MeetingId = m.MeetingId, MeetingParticipantId = p.MeetingParticipantId, SenderDisplayName = p.DisplayName, MessageType = type, BodyText = body, BodyJson = json, SequenceNumber = checked(seq + 1) };
        db.MeetingMessages.Add(msg); m.UpdatedAtUtc = DateTime.UtcNow; await Save(tx, ct);
        foreach (string name in await db.MeetingParticipants.Where(x => x.MeetingId == m.MeetingId && x.MetadataJson == OwnerBound && x.Status == "Active" && x.ParticipantType != Person && x.MeetingParticipantId != p.MeetingParticipantId).Select(x => x.DisplayName).ToArrayAsync(ct)) presence.Tell(name);
        presence.Tell(Channel(m.MeetingCode));
        return new { code = "available", msg.MeetingMessageId, msg.SequenceNumber, msg.CreatedAtUtc };
    }
    public async Task<object> Read(string code, string? name, string? token, int offset, int limit, CancellationToken ct)
    {
        CheckPage(offset, limit); Bot owner = await Owner(name, token, ct); Meeting m = await Room(code, ct); await RequireRead(m, owner, ct);
        var rows = await db.MeetingMessages.AsNoTracking().Where(x => x.MeetingId == m.MeetingId).OrderBy(x => x.SequenceNumber).ThenBy(x => x.MeetingMessageId).Skip(offset).Take(limit + 1).Select(x => new { x.MeetingMessageId, x.SequenceNumber, x.SenderDisplayName, x.MessageType, x.BodyText, x.CreatedAtUtc }).ToListAsync(ct);
        return new { code = "retrieved", meeting = Metadata(m), items = rows.Take(limit).ToArray(), nextOffset = rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null };
    }
    public async Task<object> Participants(string code, string? name, string? token, int offset, int limit, CancellationToken ct)
    {
        CheckPage(offset, limit); Bot owner = await Owner(name, token, ct); Meeting m = await Room(code, ct); await RequireRead(m, owner, ct);
        var rows = await db.MeetingParticipants.AsNoTracking().Where(x => x.MeetingId == m.MeetingId && x.MetadataJson == OwnerBound).OrderBy(x => x.JoinedAtUtc).ThenBy(x => x.MeetingParticipantId).Skip(offset).Take(limit + 1).Select(x => new { x.MeetingParticipantId, x.DisplayName, x.Role, x.Status, x.JoinedAtUtc }).ToListAsync(ct);
        return new { code = "retrieved", items = rows.Take(limit).ToArray(), nextOffset = rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null };
    }
    public async Task<object> Change(string code, string? name, string? token, string action, Guid? participantId, CancellationToken ct) =>
        await Change(code, await Owner(name, token, ct), action, participantId, ct);

    private async Task<object> Change(string code, Bot owner, string action, Guid? participantId, CancellationToken ct)
    {
        await using IDbContextTransaction? tx = await Begin(ct); Meeting m = await Room(code, ct);
        if (action == "leave")
        {
            MeetingParticipant? p = await Member(m, owner, ct); if (p?.Status != "Active" || m.CreatedByBotId == Identity(owner)) throw new NotFoundException("meeting_not_found"); p.Status = "Left";
        }
        else
        {
            RequireOwner(m, owner);
            switch (action)
            {
                case "close": if (m.Status == "Closed") return new { code = "closed", meetingCode = code }; RequireOpen(m); m.Status = "Closed"; m.ClosedAtUtc = DateTime.UtcNow; break;
                case "quarantine": m.Status = "Quarantined"; break;
                case "remove":
                    MeetingParticipant? p = await db.MeetingParticipants.SingleOrDefaultAsync(p => p.MeetingId == m.MeetingId && p.MeetingParticipantId == participantId && p.MetadataJson == OwnerBound, ct);
                    if (p == null || p.BotId == Identity(owner)) throw new NotFoundException("participant_not_found"); p.Status = "Removed"; break;
                default: throw new InvalidInputException("invalid_action");
            }
        }
        m.UpdatedAtUtc = DateTime.UtcNow;
        if (action != "quarantine")
        {
            // Within the same transaction: whoever is gone holds up no vote, and a closed meeting counts what was cast.
            await db.SaveChangesAsync(ct);
            await Resolve(m, await db.MeetingParticipants.SingleAsync(p => p.MeetingId == m.MeetingId && p.BotId == m.CreatedByBotId && p.MetadataJson == OwnerBound, ct), action == "close", ct);
        }
        await Save(tx, ct); return new { code = "updated", meetingCode = code, status = m.Status };
    }
}
