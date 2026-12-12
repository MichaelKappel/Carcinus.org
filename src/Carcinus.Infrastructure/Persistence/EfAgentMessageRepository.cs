using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfAgentMessageRepository : IAgentMessageRepository
{
    private readonly PersonaDbContext _db;

    public EfAgentMessageRepository(PersonaDbContext db) => _db = db;

    public async Task<AgentMessage> AddAsync(AgentMessage message, CancellationToken ct = default)
    {
        _db.AgentMessages.Add(message);
        await _db.SaveChangesAsync(ct);
        return message;
    }

    public async Task<List<AgentMessage>> GetInboxAsync(string agentId, Boolean includeRead, CancellationToken ct = default)
    {
        IQueryable<AgentMessage> query = _db.AgentMessages.Where(m => m.ToAgentId == agentId);
        if (!includeRead) query = query.Where(m => !m.WasRead);
        return await query.OrderByDescending(m => m.CreatedUtc).ToListAsync(ct);
    }

    public async Task<List<AgentMessage>> GetOutboxAsync(string agentId, CancellationToken ct = default) =>
        await _db.AgentMessages.Where(m => m.FromAgentId == agentId).OrderByDescending(m => m.CreatedUtc).ToListAsync(ct);

    public async Task<List<AgentMessage>> GetAllAsync(Boolean includeRead, CancellationToken ct = default) =>
        await _db.AgentMessages.OrderByDescending(m => m.CreatedUtc).Take(200).ToListAsync(ct);

    public async Task<AgentMessage?> GetByIdAsync(Guid messageId, CancellationToken ct = default) =>
        await _db.AgentMessages.FindAsync([messageId], ct);

    public async Task MarkAsReadAsync(Guid messageId, CancellationToken ct = default)
    {
        AgentMessage? msg = await _db.AgentMessages.FindAsync([messageId], ct);
        if (msg is not null) { msg.WasRead = true; await _db.SaveChangesAsync(ct); }
    }

    public async Task MarkAsAcknowledgedAsync(Guid messageId, CancellationToken ct = default)
    {
        AgentMessage? msg = await _db.AgentMessages.FindAsync([messageId], ct);
        if (msg is not null) { msg.WasAcknowledged = true; msg.WasRead = true; await _db.SaveChangesAsync(ct); }
    }

    public async Task<int> GetUnreadCountAsync(string agentId, CancellationToken ct = default) =>
        await _db.AgentMessages.CountAsync(m => m.ToAgentId == agentId && !m.WasRead, ct);

    public async Task<List<AgentMessage>> GetPendingApprovalAsync(CancellationToken ct = default) =>
        await _db.AgentMessages.Where(m => m.RequiresUserApproval && !m.WasAcknowledged)
            .OrderByDescending(m => m.CreatedUtc).ToListAsync(ct);
}
