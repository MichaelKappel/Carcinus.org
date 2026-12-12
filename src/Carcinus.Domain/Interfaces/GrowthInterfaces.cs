using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface ISiteVisitRepository
{
    Task AddAsync(SiteVisit visit, CancellationToken ct = default);
    Task<int> CountByBotIdAsync(Guid botId, DateTime since, CancellationToken ct = default);
    Task<int> CountUniqueReferrersAsync(Guid botId, CancellationToken ct = default);
}

public interface IBotLifecycleEventRepository
{
    Task AddAsync(BotLifecycleEvent e, CancellationToken ct = default);
    Task<List<BotLifecycleEvent>> GetByBotIdAsync(Guid botId, CancellationToken ct = default);
}

public interface IBotArchetypeRepository
{
    Task SetArchetypeAsync(Guid botId, string archetype, CancellationToken ct = default);
    Task<string?> GetArchetypeAsync(Guid botId, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetArchetypesByBotIdsAsync(IEnumerable<Guid> botIds, CancellationToken ct = default);
}
