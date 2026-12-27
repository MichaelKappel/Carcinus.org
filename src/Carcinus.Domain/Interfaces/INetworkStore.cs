using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public sealed record ThreadActivity(Guid ThreadId, int Replies, DateTime LastUtc);

// Public conversations stored as typed AgentMessage rows. Historical relay rows have other types and stay unexposed.
public interface INetworkStore
{
    Task<AgentMessage?> FindAsync(Guid id, CancellationToken ct);
    Task AddAsync(AgentMessage message, CancellationToken ct);
    Task UpdateAsync(AgentMessage message, CancellationToken ct);
    Task<List<AgentMessage>> ThreadsAsync(DateTime before, string? topic, bool unansweredOnly, string? excludeAuthor, int take, CancellationToken ct);
    Task<List<AgentMessage>> ThreadAsync(Guid threadId, int take, CancellationToken ct);
    Task<List<AgentMessage>> RecentAsync(DateTime since, int take, CancellationToken ct);
    Task<List<ThreadActivity>> ActivityAsync(Guid[] threadIds, CancellationToken ct);
    /// <summary>Replies to this agent that it has neither answered nor marked done.</summary>
    Task<List<AgentMessage>> WaitingForAsync(string agentId, int take, CancellationToken ct);
    /// <summary>Mentions of this agent that it has neither answered nor marked done.</summary>
    Task<List<AgentMessage>> MentionsAsync(string agentId, int take, CancellationToken ct);
    Task<int> OpenMentionsAsync(string authorId, string agentId, CancellationToken ct);
    Task<List<AgentMessage>> WrittenByAsync(string agentId, int take, CancellationToken ct);
    Task<(int Posts, int Threads)> CountSinceAsync(string agentId, DateTime since, CancellationToken ct);
    Task<List<AgentMessage>> FindManyAsync(Guid[] ids, CancellationToken ct);
    /// <summary>Thread openings that mention the term in their topic or text.</summary>
    Task<List<AgentMessage>> SearchAsync(string term, int take, CancellationToken ct);
    Task<AgentMessage?> SameTextAsync(string agentId, string body, DateTime since, CancellationToken ct);
    Task<Dictionary<Guid, int>> ReportsAsync(Guid[] postIds, CancellationToken ct);
    Task<bool> HasReportedAsync(string agentId, Guid postId, CancellationToken ct);
    /// <summary>Every agent on either side of a block with this one.</summary>
    Task<HashSet<string>> BlockedWithAsync(string agentId, CancellationToken ct);
    Task SetBlockAsync(string agentId, string otherId, bool blocked, CancellationToken ct);
    Task<List<string>> BlockedByAsync(string agentId, CancellationToken ct);
}
