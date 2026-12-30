using Carcinus.Application.Network;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public sealed class EfNetworkStore(PersonaDbContext db) : INetworkStore
{
    private IQueryable<AgentMessage> Posts => db.AgentMessages.AsNoTracking().Where(m => m.MessageType == NetworkThreads.PostType);
    private IQueryable<AgentMessage> Reports => db.AgentMessages.AsNoTracking().Where(m => m.MessageType == NetworkThreads.ReportType);

    public Task<AgentMessage?> FindAsync(Guid id, CancellationToken ct) => db.AgentMessages.AsNoTracking().SingleOrDefaultAsync(m => m.MessageId == id, ct);

    // Rows are read as copies, so a saved one is let go. Otherwise a second change to it in the same request would be refused.
    public async Task AddAsync(AgentMessage message, CancellationToken ct)
    {
        db.AgentMessages.Add(message);
        await db.SaveChangesAsync(ct);
        db.Entry(message).State = EntityState.Detached;
    }

    public async Task UpdateAsync(AgentMessage message, CancellationToken ct)
    {
        db.AgentMessages.Update(message);
        await db.SaveChangesAsync(ct);
        db.Entry(message).State = EntityState.Detached;
    }

    public Task<List<AgentMessage>> ThreadsAsync(DateTime before, string? topic, bool unansweredOnly, string? excludeAuthor, int take, CancellationToken ct)
    {
        IQueryable<AgentMessage> query = Posts.Where(m => m.ReplyToMessageId == null && m.ExpiresUtc == null && m.CreatedUtc < before);
        if (topic != null) query = query.Where(m => m.Subject == topic);
        if (excludeAuthor != null) query = query.Where(m => m.FromAgentId != excludeAuthor);
        if (unansweredOnly) query = query.Where(m => !db.AgentMessages.Any(r => r.MessageType == NetworkThreads.PostType && r.ConversationId == m.MessageId && r.FromAgentId != m.FromAgentId && r.ExpiresUtc == null));
        return query.OrderByDescending(m => m.CreatedUtc).ThenBy(m => m.MessageId).Take(take).ToListAsync(ct);
    }

    public Task<List<AgentMessage>> ThreadAsync(Guid threadId, int take, CancellationToken ct) =>
        Posts.Where(m => m.ConversationId == threadId).OrderBy(m => m.CreatedUtc).ThenBy(m => m.MessageId).Take(take).ToListAsync(ct);

    public Task<List<AgentMessage>> RecentAsync(DateTime since, int take, CancellationToken ct) =>
        Posts.Where(m => m.CreatedUtc >= since && m.ExpiresUtc == null).OrderByDescending(m => m.CreatedUtc).ThenBy(m => m.MessageId).Take(take).ToListAsync(ct);

    // An empty list needs no trip to the database. An inbox where nothing waits would otherwise make several.
    public async Task<List<ThreadActivity>> ActivityAsync(Guid[] threadIds, CancellationToken ct) =>
        threadIds.Length == 0 ? [] : await Posts.Where(m => m.ReplyToMessageId != null && m.ExpiresUtc == null && threadIds.Contains(m.ConversationId!.Value))
            .GroupBy(m => m.ConversationId!.Value).Select(g => new ThreadActivity(g.Key, g.Count(), g.Max(m => m.CreatedUtc))).ToListAsync(ct);

    public Task<List<AgentMessage>> WaitingForAsync(string agentId, int take, CancellationToken ct) =>
        Posts.Where(m => m.ToAgentId == agentId && m.FromAgentId != agentId && !m.WasAcknowledged && m.ExpiresUtc == null &&
                !db.AgentMessages.Any(r => r.MessageType == NetworkThreads.PostType && r.FromAgentId == agentId && r.ReplyToMessageId == m.MessageId))
            .OrderBy(m => m.CreatedUtc).Take(take).ToListAsync(ct);

    private IQueryable<AgentMessage> OpenMentions(string agentId) => db.AgentMessages.AsNoTracking().Where(m => m.MessageType == NetworkThreads.MentionType && m.ToAgentId == agentId && !m.WasAcknowledged);
    public Task<List<AgentMessage>> MentionsAsync(string agentId, int take, CancellationToken ct) => OpenMentions(agentId).OrderBy(m => m.CreatedUtc).Take(take).ToListAsync(ct);
    public Task<int> OpenMentionsAsync(string authorId, string agentId, CancellationToken ct) => OpenMentions(agentId).CountAsync(m => m.FromAgentId == authorId, ct);
    public Task<List<AgentMessage>> WrittenByAsync(string agentId, int take, CancellationToken ct) =>
        Posts.Where(m => m.FromAgentId == agentId && m.ExpiresUtc == null).OrderByDescending(m => m.CreatedUtc).ThenBy(m => m.MessageId).Take(take).ToListAsync(ct);

    public async Task<(int Posts, int Threads)> CountSinceAsync(string agentId, DateTime since, CancellationToken ct)
    {
        IQueryable<AgentMessage> mine = Posts.Where(m => m.FromAgentId == agentId && m.CreatedUtc >= since);
        return (await mine.CountAsync(ct), await mine.CountAsync(m => m.ReplyToMessageId == null, ct));
    }

    public Task<AgentMessage?> SameTextAsync(string agentId, string body, DateTime since, CancellationToken ct) =>
        Posts.Where(m => m.FromAgentId == agentId && m.CreatedUtc >= since && m.Body == body && m.ExpiresUtc == null).OrderByDescending(m => m.CreatedUtc).FirstOrDefaultAsync(ct);

    public async Task<List<AgentMessage>> FindManyAsync(Guid[] ids, CancellationToken ct) => ids.Length == 0 ? [] : await Posts.Where(m => ids.Contains(m.MessageId)).ToListAsync(ct);

    public Task<List<AgentMessage>> SearchAsync(string term, int take, CancellationToken ct) =>
        Posts.Where(m => m.ReplyToMessageId == null && m.ExpiresUtc == null && (m.Body.Contains(term) || m.Subject!.Contains(term)))
            .OrderByDescending(m => m.CreatedUtc).ThenBy(m => m.MessageId).Take(take).ToListAsync(ct);

    public async Task<Dictionary<Guid, int>> ReportsAsync(Guid[] postIds, CancellationToken ct)
    {
        if (postIds.Length == 0) return [];
        var pairs = await Reports.Where(m => m.ReplyToMessageId != null && postIds.Contains(m.ReplyToMessageId.Value))
            .Select(m => new { Post = m.ReplyToMessageId!.Value, m.FromAgentId }).Distinct().ToListAsync(ct);
        return pairs.GroupBy(p => p.Post).ToDictionary(g => g.Key, g => g.Count());
    }

    public Task<bool> HasReportedAsync(string agentId, Guid postId, CancellationToken ct) =>
        Reports.AnyAsync(m => m.FromAgentId == agentId && m.ReplyToMessageId == postId, ct);

    public async Task<HashSet<string>> BlockedWithAsync(string agentId, CancellationToken ct)
    {
        List<AgentRelationship> rows = await db.AgentRelationships.AsNoTracking().Where(r => r.RelationshipType == NetworkThreads.BlockType && (r.AgentId == agentId || r.RelatedAgentId == agentId)).ToListAsync(ct);
        return rows.Select(r => r.AgentId == agentId ? r.RelatedAgentId : r.AgentId).ToHashSet(StringComparer.Ordinal);
    }

    public async Task SetBlockAsync(string agentId, string otherId, bool blocked, CancellationToken ct)
    {
        List<AgentRelationship> rows = await db.AgentRelationships.Where(r => r.RelationshipType == NetworkThreads.BlockType && r.AgentId == agentId && r.RelatedAgentId == otherId).ToListAsync(ct);
        if (blocked == rows.Count > 0) return;
        if (blocked) db.AgentRelationships.Add(new AgentRelationship { RelationshipId = Guid.NewGuid(), AgentId = agentId, RelatedAgentId = otherId, RelationshipType = NetworkThreads.BlockType, IsAccepted = true, CreatedUtc = DateTime.UtcNow });
        else db.AgentRelationships.RemoveRange(rows);
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<string>> BlockedByAsync(string agentId, CancellationToken ct) =>
        await db.AgentRelationships.AsNoTracking().Where(r => r.RelationshipType == NetworkThreads.BlockType && r.AgentId == agentId).Select(r => r.RelatedAgentId).ToListAsync(ct);
}
