using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public sealed record FooterStatisticsCounts(long RegisteredUsers, IReadOnlyDictionary<string, long> PageHits, string DatabaseVersion);

/// <summary>Persists buffered HTML visits and reads aggregate public footer statistics.</summary>
public interface IFooterStatisticsRepository
{
    Task SaveVisitsAsync(IReadOnlyList<SiteVisit> visits, CancellationToken cancellationToken);
    Task<FooterStatisticsCounts> ReadCountsAsync(CancellationToken cancellationToken);
}
