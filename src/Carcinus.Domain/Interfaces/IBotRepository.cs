using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IBotRepository
{
    Task<Bot?> GetByBotNameAsync(string botName, CancellationToken ct = default);
    Task<Bot?> GetByIdAsync(Guid botId, CancellationToken ct = default);
    /// <summary>The names of these accounts. An account that no longer exists is left out.</summary>
    Task<Dictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> botIds, CancellationToken ct = default);
    Task<bool> ExistsAsync(string botName, CancellationToken ct = default);
    Task AddAsync(Bot bot, CancellationToken ct = default);
    Task<bool> TryRotateTokenAsync(Bot expected, string hash, string salt, DateTime updatedUtc, CancellationToken ct = default);
}
