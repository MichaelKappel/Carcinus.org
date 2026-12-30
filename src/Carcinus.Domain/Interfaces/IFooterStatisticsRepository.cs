using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public sealed record FooterStatisticsCounts(long RegisteredUsers, string DatabaseVersion);

/// <summary>Stores page visits and reads what the footer of every page shows.</summary>
public interface IFooterStatisticsRepository
{
    /// <summary>Safe to repeat with the same visits.</summary>
    Task SaveVisitsAsync(IReadOnlyList<SiteVisit> visits, CancellationToken ct);
    Task<FooterStatisticsCounts> ReadCountsAsync(CancellationToken ct);

    /// <summary>Visits by address. It reads the whole table, which only grows.</summary>
    Task<IReadOnlyDictionary<string, long>> CountVisitsAsync(CancellationToken ct);
}
