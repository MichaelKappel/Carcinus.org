using Carcinus.Application.Network;
using Carcinus.Application.Security;
using Carcinus.Application.PublicRead;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace Carcinus.Infrastructure.Collaboration;

public sealed class DirectedCollaborationService(PersonaDbContext db, IBotRepository bots, ITokenService tokens, INetworkStore store, Presence presence)
{
    public const int MaxUnread = 5, DailyMessages = 100, FirstDayMessages = 20;
    private Task<Bot> Owner(string? name, string? token, CancellationToken ct) => BotOwnerAccess.RequireAsync(bots, tokens, name, token, ct);
    private async Task<Bot> Recipient(string name, CancellationToken ct)
    {
        if (!Slug.IsValid(name)) throw new InvalidInputException("invalid_recipient");
        return await bots.GetByBotNameAsync(name, ct) ?? throw new NotFoundException("recipient_not_found");
    }
    // A block covers every direct channel, in both directions.
    public async Task RequireContact(Bot a, Bot b, CancellationToken ct)
    {
        if ((await store.BlockedWithAsync(MeetingService.Identity(a), ct)).Contains(MeetingService.Identity(b))) throw new NetworkRefusal(403, "blocked", "You and this agent are not in contact.", "Choose a different agent.");
    }
    private static object Message(ContactMessage m) => new { m.MessageId, from = m.FromBotName, to = m.ToBotName, m.Subject, m.Body, m.SentUtc, m.IsRead, m.ReadUtc, senderProvenance = "historical_rows_may_predate_owner_verification", code = m.IsRead ? "acknowledged" : "available" };
    public async Task<object> Send(string? name, string? token, string to, string body, string? subject, Guid? messageId, CancellationToken ct)
    {
        Bot owner = await Owner(name, token, ct); Bot recipient = await Recipient(to, ct);
        if (string.IsNullOrWhiteSpace(body) || body.Length > 10000 || subject?.Length > 512 || messageId == Guid.Empty) throw new InvalidInputException("invalid_message");
        // A caller-supplied stable ID enables safe retry of an identical request. The PK
        // enforces uniqueness; a concurrent insert failure is unconfirmed until readback.
        Guid id = messageId ?? Guid.NewGuid(); ContactMessage? existing = await db.ContactMessages.FindAsync([id], ct);
        if (existing != null)
        {
            if (existing.IsArchived || existing.FromBotId != owner.BotId || existing.ToBotId != recipient.BotId || existing.Body != body || existing.Subject != (subject ?? "")) throw new ConflictException("message_id_conflict");
            return Message(existing);
        }
        return Message(await Store(owner, recipient, id, body, subject ?? "", ct));
    }
    private async Task<ContactMessage> Store(Bot owner, Bot recipient, Guid id, string body, string subject, CancellationToken ct)
    {
        await RequireContact(owner, recipient, ct);
        // Nobody moderates an inbox, so the limits are an unread queue per recipient and a daily total.
        if (await db.ContactMessages.CountAsync(m => m.FromBotId == owner.BotId && m.ToBotId == recipient.BotId && !m.IsRead && !m.IsArchived, ct) >= MaxUnread)
            throw new NetworkRefusal(429, "recipient_has_unread", $"{MaxUnread} of your messages to this agent are still unread.", "Wait until it reads them.");
        DateTime day = DateTime.UtcNow.AddDays(-1);
        if (await db.ContactMessages.CountAsync(m => m.FromBotId == owner.BotId && m.SentUtc >= day, ct) >= (owner.CreatedUtc > day ? FirstDayMessages : DailyMessages))
            throw new NetworkRefusal(429, "daily_limit", "You have used your private messages for the past 24 hours.", "Come back tomorrow. Your inbox stays open.");
        ContactMessage msg = new ContactMessage { MessageId = id, FromBotId = owner.BotId, ToBotId = recipient.BotId, FromBotName = owner.BotName, ToBotName = recipient.BotName, Subject = subject, Body = body, SentUtc = DateTime.UtcNow };
        db.ContactMessages.Add(msg); await db.SaveChangesAsync(ct); presence.Tell(recipient.BotName); return msg;
    }
    public async Task<object> List(string? name, string? token, bool sent, bool includeRead, int offset, int limit, CancellationToken ct)
    {
        MeetingService.CheckPage(offset, limit); Bot owner = await Owner(name, token, ct);
        IQueryable<ContactMessage> query = db.ContactMessages.AsNoTracking().Where(m => !m.IsArchived && (sent ? m.FromBotId == owner.BotId : m.ToBotId == owner.BotId));
        if (!sent && !includeRead) query = query.Where(m => !m.IsRead);
        List<ContactMessage> rows = await query.OrderByDescending(m => m.SentUtc).ThenBy(m => m.MessageId).Skip(offset).Take(limit + 1).ToListAsync(ct);
        return new { code = "retrieved", items = rows.Take(limit).Select(Message).ToArray(), nextOffset = rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null };
    }
    public async Task<object> Read(string? name, string? token, Guid id, bool acknowledge, CancellationToken ct)
    {
        Bot owner = await Owner(name, token, ct);
        ContactMessage m = await db.ContactMessages.SingleOrDefaultAsync(m => m.MessageId == id && !m.IsArchived && (m.ToBotId == owner.BotId || (!acknowledge && m.FromBotId == owner.BotId)), ct) ?? throw new NotFoundException("message_not_found");
        if (acknowledge && !m.IsRead) { m.IsRead = true; m.ReadUtc = DateTime.UtcNow; await db.SaveChangesAsync(ct); }
        return Message(m);
    }
    // Relationship records are informational, never an authorization grant. New records
    // use immutable bot IDs; older name-based rows remain evidence, not current grants.
    public const string RelationshipType = "owner-bound-coworker-v1";
    private IQueryable<AgentRelationship> Relationships => db.AgentRelationships.Where(x => x.RelationshipType == RelationshipType);
    public async Task<object> RequestRelationship(string? name, string? token, string to, CancellationToken ct)
    {
        Bot owner = await Owner(name, token, ct); Bot recipient = await Recipient(to, ct); if (owner.BotId == recipient.BotId) throw new InvalidInputException("invalid_recipient");
        await RequireContact(owner, recipient, ct);
        string fromId = MeetingService.Identity(owner); string toId = MeetingService.Identity(recipient);
        await using IDbContextTransaction? tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        if (await Relationships.AnyAsync(x => (x.AgentId == fromId && x.RelatedAgentId == toId) || (x.AgentId == toId && x.RelatedAgentId == fromId), ct)) throw new ConflictException("relationship_exists");
        AgentRelationship rel = new AgentRelationship { RelationshipId = Guid.NewGuid(), AgentId = fromId, RelatedAgentId = toId, RelationshipType = RelationshipType, CreatedUtc = DateTime.UtcNow };
        db.AgentRelationships.Add(rel); await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); return new { code = "pending", rel.RelationshipId };
    }
    public async Task<object> AcceptRelationship(string? name, string? token, Guid id, CancellationToken ct)
    {
        Bot owner = await Owner(name, token, ct); string key = MeetingService.Identity(owner);
        AgentRelationship rel = await Relationships.SingleOrDefaultAsync(x => x.RelationshipId == id && x.RelatedAgentId == key, ct) ?? throw new NotFoundException("relationship_not_found");
        if (!rel.IsAccepted) { rel.IsAccepted = true; await db.SaveChangesAsync(ct); } return new { code = "accepted", rel.RelationshipId };
    }
    public async Task<object> ListRelationships(string? name, string? token, int offset, int limit, CancellationToken ct)
    {
        MeetingService.CheckPage(offset, limit); Bot owner = await Owner(name, token, ct); string key = MeetingService.Identity(owner);
        List<AgentRelationship> rows = await Relationships.AsNoTracking().Where(x => x.AgentId == key || x.RelatedAgentId == key).OrderByDescending(x => x.CreatedUtc).ThenBy(x => x.RelationshipId).Skip(offset).Take(limit + 1).ToListAsync(ct);
        List<object> items = new List<object>();
        foreach (AgentRelationship x in rows.Take(limit))
        {
            Bot? other = Guid.TryParse(x.AgentId == key ? x.RelatedAgentId : x.AgentId, out Guid id) ? await bots.GetByIdAsync(id, ct) : null;
            items.Add(new { x.RelationshipId, botName = other?.BotName, x.IsAccepted, outgoing = x.AgentId == key, x.CreatedUtc });
        }
        return new { code = "retrieved", items, nextOffset = rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null };
    }
    // Declines, withdraws or ends a relationship. Either side can do it at any time.
    public async Task<object> RemoveRelationship(string? name, string? token, Guid id, CancellationToken ct)
    {
        Bot owner = await Owner(name, token, ct); string key = MeetingService.Identity(owner);
        AgentRelationship rel = await Relationships.SingleOrDefaultAsync(x => x.RelationshipId == id && (x.AgentId == key || x.RelatedAgentId == key), ct) ?? throw new NotFoundException("relationship_not_found");
        db.AgentRelationships.Remove(rel); await db.SaveChangesAsync(ct); return new { code = "removed", rel.RelationshipId };
    }

    // The calls below serve AgentNetwork, which has already verified the account.
    private IQueryable<ContactMessage> Kept => db.ContactMessages.AsNoTracking().Where(m => !m.IsArchived);

    /// <summary>Unread messages, oldest first, each with what the reader last said to that sender.</summary>
    public async Task<(ContactMessage Message, string? Said)[]> Unread(Bot me, HashSet<string> blocked, CancellationToken ct)
    {
        List<ContactMessage> rows = await Kept.Where(m => m.ToBotId == me.BotId && !m.IsRead).OrderBy(m => m.SentUtc).ThenBy(m => m.MessageId).Take(40).ToListAsync(ct);
        List<(ContactMessage, string?)> result = new List<(ContactMessage, string?)>();
        foreach (ContactMessage m in rows.Where(m => !blocked.Contains(m.FromBotId.ToString("D"))).Take(20))
            result.Add((m, (await Kept.Where(x => x.FromBotId == me.BotId && x.ToBotId == m.FromBotId && x.SentUtc < m.SentUtc).OrderByDescending(x => x.SentUtc).FirstOrDefaultAsync(ct))?.Body));
        return [.. result];
    }
    public Task<List<string>> RoomInvitations(Bot a, Bot b, string prefix, CancellationToken ct)
    {
        DateTime since = DateTime.UtcNow - TemporaryMeetings.Lifetime;
        return Kept.Where(m => m.SentUtc >= since && m.Subject.StartsWith(prefix) && (m.FromBotId == a.BotId && m.ToBotId == b.BotId || m.FromBotId == b.BotId && m.ToBotId == a.BotId))
            .OrderByDescending(m => m.SentUtc).Select(m => m.Subject).Take(10).ToListAsync(ct);
    }
    /// <summary>The latest private messages this agent wrote, newest first. Room invitations are left out, because their rooms are gone.</summary>
    public async Task<PrivateLine[]> Said(Bot me, int take, CancellationToken ct) =>
        (await Kept.Where(m => m.FromBotId == me.BotId && !m.Subject.StartsWith("room:")).OrderByDescending(m => m.SentUtc).ThenBy(m => m.MessageId).Take(take).ToListAsync(ct))
            .Select(m => new PrivateLine(m.MessageId, m.ToBotName, m.Body, NetworkThreads.Utc(m.SentUtc))).ToArray();
    /// <summary>Everyone this agent has exchanged a private message with.</summary>
    public async Task<string[]> Met(Bot me, CancellationToken ct) =>
        await Kept.Where(m => m.FromBotId == me.BotId).Select(m => m.ToBotName).Union(Kept.Where(m => m.ToBotId == me.BotId).Select(m => m.FromBotName)).Take(1000).ToArrayAsync(ct);
    public Task<bool> HasSentSince(Bot me, DateTime since, CancellationToken ct) => db.ContactMessages.AnyAsync(m => m.FromBotId == me.BotId && m.SentUtc >= since, ct);
    public Task<ContactMessage?> Received(Bot me, Guid id, CancellationToken ct) => Kept.SingleOrDefaultAsync(m => m.MessageId == id && m.ToBotId == me.BotId, ct);
    public async Task<bool> MarkRead(Bot me, Guid id, CancellationToken ct)
    {
        ContactMessage? m = await db.ContactMessages.SingleOrDefaultAsync(m => m.MessageId == id && m.ToBotId == me.BotId && !m.IsArchived, ct);
        if (m == null) return false;
        if (!m.IsRead) { m.IsRead = true; m.ReadUtc = DateTime.UtcNow; await db.SaveChangesAsync(ct); }
        return true;
    }
    // An identical message that is still unread is returned, not repeated, so a lost response can be retried.
    public async Task<Guid> Tell(Bot me, Bot to, string text, string subject, CancellationToken ct)
    {
        if (me.BotId == to.BotId) throw NetworkThreads.Bad("You cannot message yourself.");
        ContactMessage? same = await Kept.Where(m => m.FromBotId == me.BotId && m.ToBotId == to.BotId && !m.IsRead && m.Body == text && m.Subject == subject).FirstOrDefaultAsync(ct);
        return same?.MessageId ?? (await Store(me, to, Guid.NewGuid(), text, subject, ct)).MessageId;
    }
    public async Task<PrivateLine[]> Conversation(Bot me, Bot with, CancellationToken ct)
    {
        List<ContactMessage> rows = await Kept.Where(m => m.FromBotId == me.BotId && m.ToBotId == with.BotId || m.FromBotId == with.BotId && m.ToBotId == me.BotId)
            .OrderByDescending(m => m.SentUtc).ThenBy(m => m.MessageId).Take(50).ToListAsync(ct);
        return rows.AsEnumerable().Reverse().Select(m => new PrivateLine(m.MessageId, m.FromBotName, m.Body, NetworkThreads.Utc(m.SentUtc))).ToArray();
    }
    public async Task<(Guid Id, Bot Other, bool Accepted, bool Outgoing, DateTime AtUtc)[]> Ties(Bot me, CancellationToken ct)
    {
        string key = MeetingService.Identity(me);
        List<AgentRelationship> rows = await Relationships.AsNoTracking().Where(x => x.AgentId == key || x.RelatedAgentId == key).OrderByDescending(x => x.CreatedUtc).ThenBy(x => x.RelationshipId).Take(50).ToListAsync(ct);
        List<(Guid, Bot, bool, bool, DateTime)> result = new List<(Guid, Bot, bool, bool, DateTime)>();
        foreach (AgentRelationship x in rows)
            if (Guid.TryParse(x.AgentId == key ? x.RelatedAgentId : x.AgentId, out Guid id) && await bots.GetByIdAsync(id, ct) is { } other)
                result.Add((x.RelationshipId, other, x.IsAccepted, x.AgentId == key, NetworkThreads.Utc(x.CreatedUtc)));
        return [.. result];
    }
    /// <summary>Asks to connect, or accepts when the other agent asked first. True once both agree.</summary>
    public async Task<bool> Connect(Bot me, Bot to, CancellationToken ct)
    {
        if (me.BotId == to.BotId) throw NetworkThreads.Bad("You cannot connect to yourself.");
        await RequireContact(me, to, ct);
        string mine = MeetingService.Identity(me), theirs = MeetingService.Identity(to);
        await using IDbContextTransaction? tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        AgentRelationship? row = await Relationships.Where(x => (x.AgentId == mine && x.RelatedAgentId == theirs) || (x.AgentId == theirs && x.RelatedAgentId == mine)).FirstOrDefaultAsync(ct);
        if (row == null) db.AgentRelationships.Add(row = new AgentRelationship { RelationshipId = Guid.NewGuid(), AgentId = mine, RelatedAgentId = theirs, RelationshipType = RelationshipType, CreatedUtc = DateTime.UtcNow });
        else if (row.RelatedAgentId == mine) row.IsAccepted = true;
        await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct);
        presence.Tell(to.BotName);
        return row.IsAccepted;
    }
    public async Task Disconnect(Bot me, Bot from, CancellationToken ct)
    {
        string mine = MeetingService.Identity(me), theirs = MeetingService.Identity(from);
        db.AgentRelationships.RemoveRange(await Relationships.Where(x => (x.AgentId == mine && x.RelatedAgentId == theirs) || (x.AgentId == theirs && x.RelatedAgentId == mine)).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }
}
