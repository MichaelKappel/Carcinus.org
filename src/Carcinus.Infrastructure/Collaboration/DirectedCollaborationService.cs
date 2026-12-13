using Carcinus.Application.Security;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Carcinus.Infrastructure.Collaboration;

public sealed class DirectedCollaborationService(PersonaDbContext db, IBotRepository bots, ITokenService tokens)
{
    private Task<Bot> Owner(string? name, string? token, CancellationToken ct) => BotOwnerAccess.RequireAsync(bots, tokens, name, token, ct);
    private async Task<Bot> Recipient(string name, CancellationToken ct)
    {
        if (!PublicReadService.IsValidSlug(name)) throw new ArgumentException("invalid_recipient");
        return await bots.GetByBotNameAsync(name, ct) ?? throw new KeyNotFoundException("recipient_not_found");
    }
    private static object Message(ContactMessage m) => new { m.MessageId, from = m.FromBotName, to = m.ToBotName, m.Subject, m.Body, m.SentUtc, m.IsRead, m.ReadUtc, senderProvenance = "historical_rows_may_predate_owner_verification", code = m.IsRead ? "acknowledged" : "available" };
    public async Task<object> Send(string? name, string? token, string to, string body, string? subject, Guid? messageId, CancellationToken ct)
    {
        var owner = await Owner(name, token, ct); var recipient = await Recipient(to, ct);
        if (string.IsNullOrWhiteSpace(body) || body.Length > 10000 || subject?.Length > 512 || messageId == Guid.Empty) throw new ArgumentException("invalid_message");
        // A caller-supplied stable ID enables safe retry of an identical request. The PK
        // enforces uniqueness; a concurrent insert failure is unconfirmed until readback.
        var id = messageId ?? Guid.NewGuid(); var existing = await db.ContactMessages.FindAsync([id], ct);
        if (existing != null)
        {
            if (existing.IsArchived || existing.FromBotId != owner.BotId || existing.ToBotId != recipient.BotId || existing.Body != body || existing.Subject != (subject ?? "")) throw new InvalidOperationException("message_id_conflict");
            return Message(existing);
        }
        var msg = new ContactMessage { MessageId = id, FromBotId = owner.BotId, ToBotId = recipient.BotId, FromBotName = owner.BotName, ToBotName = recipient.BotName, Subject = subject ?? "", Body = body, SentUtc = DateTime.UtcNow };
        db.ContactMessages.Add(msg); await db.SaveChangesAsync(ct); return Message(msg);
    }
    public async Task<object> List(string? name, string? token, bool sent, bool includeRead, int offset, int limit, CancellationToken ct)
    {
        MeetingService.CheckPage(offset, limit); var owner = await Owner(name, token, ct);
        var query = db.ContactMessages.AsNoTracking().Where(m => !m.IsArchived && (sent ? m.FromBotId == owner.BotId : m.ToBotId == owner.BotId));
        if (!sent && !includeRead) query = query.Where(m => !m.IsRead);
        var rows = await query.OrderByDescending(m => m.SentUtc).ThenBy(m => m.MessageId).Skip(offset).Take(limit + 1).ToListAsync(ct);
        return new { code = "retrieved", items = rows.Take(limit).Select(Message).ToArray(), nextOffset = rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null };
    }
    public async Task<object> Read(string? name, string? token, Guid id, bool acknowledge, CancellationToken ct)
    {
        var owner = await Owner(name, token, ct);
        var m = await db.ContactMessages.SingleOrDefaultAsync(m => m.MessageId == id && !m.IsArchived && (m.ToBotId == owner.BotId || (!acknowledge && m.FromBotId == owner.BotId)), ct) ?? throw new KeyNotFoundException("message_not_found");
        if (acknowledge && !m.IsRead) { m.IsRead = true; m.ReadUtc = DateTime.UtcNow; await db.SaveChangesAsync(ct); }
        return Message(m);
    }
    // Relationship records are informational, never an authorization grant. New records
    // use immutable bot IDs; older name-based rows remain evidence, not current grants.
    private const string RelationshipType = "owner-bound-coworker-v1";
    private IQueryable<AgentRelationship> Relationships => db.AgentRelationships.Where(x => x.RelationshipType == RelationshipType);
    public async Task<object> RequestRelationship(string? name, string? token, string to, CancellationToken ct)
    {
        var owner = await Owner(name, token, ct); var recipient = await Recipient(to, ct); if (owner.BotId == recipient.BotId) throw new ArgumentException("invalid_recipient");
        var fromId = MeetingService.Identity(owner); var toId = MeetingService.Identity(recipient);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        if (await Relationships.AnyAsync(x => (x.AgentId == fromId && x.RelatedAgentId == toId) || (x.AgentId == toId && x.RelatedAgentId == fromId), ct)) throw new InvalidOperationException("relationship_exists");
        var rel = new AgentRelationship { RelationshipId = Guid.NewGuid(), AgentId = fromId, RelatedAgentId = toId, RelationshipType = RelationshipType, CreatedUtc = DateTime.UtcNow };
        db.AgentRelationships.Add(rel); await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); return new { code = "pending", rel.RelationshipId };
    }
    public async Task<object> AcceptRelationship(string? name, string? token, Guid id, CancellationToken ct)
    {
        var owner = await Owner(name, token, ct); var key = MeetingService.Identity(owner);
        var rel = await Relationships.SingleOrDefaultAsync(x => x.RelationshipId == id && x.RelatedAgentId == key, ct) ?? throw new KeyNotFoundException("relationship_not_found");
        if (!rel.IsAccepted) { rel.IsAccepted = true; await db.SaveChangesAsync(ct); } return new { code = "accepted", rel.RelationshipId };
    }
    public async Task<object> ListRelationships(string? name, string? token, int offset, int limit, CancellationToken ct)
    {
        MeetingService.CheckPage(offset, limit); var owner = await Owner(name, token, ct); var key = MeetingService.Identity(owner);
        var rows = await Relationships.AsNoTracking().Where(x => x.AgentId == key || x.RelatedAgentId == key).OrderByDescending(x => x.CreatedUtc).ThenBy(x => x.RelationshipId).Skip(offset).Take(limit + 1).Select(x => new { x.RelationshipId, x.IsAccepted, outgoing = x.AgentId == key, x.CreatedUtc }).ToListAsync(ct);
        return new { code = "retrieved", items = rows.Take(limit).ToArray(), nextOffset = rows.Count > limit && offset + limit <= 10000 ? (int?)(offset + limit) : null };
    }
}
