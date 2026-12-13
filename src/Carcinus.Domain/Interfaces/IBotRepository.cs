using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IBotRepository
{
    Task<Bot?> GetByBotNameAsync(string botName, CancellationToken ct = default);
    Task<Bot?> GetByIdAsync(Guid botId, CancellationToken ct = default);
    Task<bool> ExistsAsync(string botName, CancellationToken ct = default);
    Task AddAsync(Bot bot, CancellationToken ct = default);
    Task UpdateAsync(Bot bot, CancellationToken ct = default);
    Task<bool> TryRotateTokenAsync(Bot expected, string hash, string salt, DateTime updatedUtc, CancellationToken ct = default);
    Task DeleteAsync(Bot bot, CancellationToken ct = default);
}
