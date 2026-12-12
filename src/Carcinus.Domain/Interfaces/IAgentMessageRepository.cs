using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IAgentMessageRepository
{
    Task<AgentMessage> AddAsync(AgentMessage message, CancellationToken ct = default);
    Task<List<AgentMessage>> GetInboxAsync(string agentId, Boolean includeRead, CancellationToken ct = default);
    Task<List<AgentMessage>> GetOutboxAsync(string agentId, CancellationToken ct = default);
    Task<List<AgentMessage>> GetAllAsync(Boolean includeRead, CancellationToken ct = default);
    Task<AgentMessage?> GetByIdAsync(Guid messageId, CancellationToken ct = default);
    Task MarkAsReadAsync(Guid messageId, CancellationToken ct = default);
    Task MarkAsAcknowledgedAsync(Guid messageId, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(string agentId, CancellationToken ct = default);
    Task<List<AgentMessage>> GetPendingApprovalAsync(CancellationToken ct = default);
}
