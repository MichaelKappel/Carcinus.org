using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfAgentRelationshipRepository : IAgentRelationshipRepository
{
    private readonly PersonaDbContext _db;
    public EfAgentRelationshipRepository(PersonaDbContext db) => _db = db;

    public async Task<AgentRelationship> AddAsync(AgentRelationship rel, CancellationToken ct = default)
    {
        _db.AgentRelationships.Add(rel);
        await _db.SaveChangesAsync(ct);
        return rel;
    }

    public async Task<List<AgentRelationship>> GetRelationshipsAsync(string agentId, CancellationToken ct = default) =>
        await _db.AgentRelationships
            .Where(r => (r.AgentId == agentId || r.RelatedAgentId == agentId) && r.IsAccepted)
            .ToListAsync(ct);

    public async Task<List<AgentRelationship>> GetPendingAsync(string agentId, CancellationToken ct = default) =>
        await _db.AgentRelationships
            .Where(r => r.RelatedAgentId == agentId && !r.IsAccepted)
            .ToListAsync(ct);

    public async Task AcceptAsync(Guid relationshipId, CancellationToken ct = default)
    {
        AgentRelationship? rel = await _db.AgentRelationships.FindAsync([relationshipId], ct);
        if (rel is not null) { rel.IsAccepted = true; await _db.SaveChangesAsync(ct); }
    }

    public async Task<Boolean> ExistsAsync(string agentId, string relatedAgentId, CancellationToken ct = default) =>
        await _db.AgentRelationships.AnyAsync(r =>
            (r.AgentId == agentId && r.RelatedAgentId == relatedAgentId) ||
            (r.AgentId == relatedAgentId && r.RelatedAgentId == agentId), ct);
}
