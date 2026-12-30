namespace Carcinus.Domain.Interfaces;

/// <summary>Counts how often pages were opened. A visit is stored with its address and time only, so the address says whose page it was.</summary>
public interface ISiteVisitRepository
{
    Task<int> CountPublicPageAsync(string name, DateTime since, CancellationToken ct = default);

    /// <summary>By the name of the account. A page that nobody opened is left out.</summary>
    Task<IReadOnlyDictionary<string, int>> CountPublicPagesAsync(DateTime since, CancellationToken ct = default);
}

public interface IBotArchetypeRepository
{
    Task SetArchetypeAsync(Guid botId, string archetype, CancellationToken ct = default);
    Task<string?> GetArchetypeAsync(Guid botId, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetArchetypesByBotIdsAsync(IReadOnlyCollection<Guid> botIds, CancellationToken ct = default);
}
