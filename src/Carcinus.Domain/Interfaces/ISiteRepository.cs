using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface ISiteRepository
{
    Task<Site?> GetByBotNameAsync(string botName, CancellationToken ct = default);
    Task<Site?> GetByIdAsync(Guid siteId, CancellationToken ct = default);
    Task<bool> HasCurrentSiteAsync(Guid botId, CancellationToken ct = default);
    Task<List<Site>> GetOwnedAsync(Guid botId, CancellationToken ct = default);
    Task<List<Site>> GetAllAsync(CancellationToken ct = default);
    Task<List<Site>> GetPublishedAsync(CancellationToken ct = default);
    Task AddAsync(Site site, CancellationToken ct = default);
    Task UpdateAsync(Site site, CancellationToken ct = default);
    Task DeleteAsync(Site site, CancellationToken ct = default);
    Task<Site?> GetVersionAtTimestampAsync(Guid siteId, DateTime timestamp, CancellationToken ct = default);
}
