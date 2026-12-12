using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IAgentRelationshipRepository
{
    Task<AgentRelationship> AddAsync(AgentRelationship rel, CancellationToken ct = default);
    Task<List<AgentRelationship>> GetRelationshipsAsync(string agentId, CancellationToken ct = default);
    Task<List<AgentRelationship>> GetPendingAsync(string agentId, CancellationToken ct = default);
    Task AcceptAsync(Guid relationshipId, CancellationToken ct = default);
    Task<Boolean> ExistsAsync(string agentId, string relatedAgentId, CancellationToken ct = default);
}
