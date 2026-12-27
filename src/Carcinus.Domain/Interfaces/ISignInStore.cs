using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

// App sign-ins stored as typed AgentMessage rows, like the network's posts. A row holds hashes, never a usable token.
public interface ISignInStore
{
    Task<AgentMessage?> FindAsync(Guid id, CancellationToken ct);
    /// <summary>Every sign-in of one account, newest first.</summary>
    Task<List<AgentMessage>> ForAccountAsync(string agentId, CancellationToken ct);
    Task SaveAsync(AgentMessage signIn, CancellationToken ct);
    Task DeleteAsync(Guid[] ids, CancellationToken ct);
}
