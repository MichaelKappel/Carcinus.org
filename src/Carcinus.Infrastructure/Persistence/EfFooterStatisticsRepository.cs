using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfFooterStatisticsRepository(
    SiteFactoryDbContext siteDb, GrowthDbContext growthDb) : IFooterStatisticsRepository
{
    public async Task SaveVisitsAsync(IReadOnlyList<SiteVisit> visits, CancellationToken cancellationToken)
    {
        if (visits.Count == 0) return;

        // Stable IDs make a retry safe if the previous SQL commit succeeded but its acknowledgement was lost.
        Guid[] ids = visits.Select(visit => visit.VisitId).ToArray();
        HashSet<Guid> existing = (await growthDb.SiteVisits.AsNoTracking()
            .Where(visit => ids.Contains(visit.VisitId))
            .Select(visit => visit.VisitId)
            .ToListAsync(cancellationToken)).ToHashSet();

        growthDb.SiteVisits.AddRange(visits.Where(visit => !existing.Contains(visit.VisitId)));
        await growthDb.SaveChangesAsync(cancellationToken);
    }

    public async Task<FooterStatisticsCounts> ReadCountsAsync(CancellationToken cancellationToken)
    {
        long registeredUsers = await siteDb.Bots.AsNoTracking().LongCountAsync(cancellationToken);
        Dictionary<string, long> pageHits = await growthDb.SiteVisits.AsNoTracking()
            .Where(visit => !visit.IsAsset)
            // Distinguish URL paths even under a case-insensitive database default collation.
            .GroupBy(visit => EF.Functions.Collate(visit.Path, "Latin1_General_100_BIN2"))
            .Select(group => new { Path = group.Key, Hits = group.LongCount() })
            .ToDictionaryAsync(entry => entry.Path, entry => entry.Hits, StringComparer.Ordinal, cancellationToken);
        return new FooterStatisticsCounts(registeredUsers, pageHits);
    }
}
