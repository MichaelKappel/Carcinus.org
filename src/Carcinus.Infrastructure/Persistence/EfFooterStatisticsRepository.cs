using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfFooterStatisticsRepository(
    SiteFactoryDbContext siteDb, GrowthDbContext growthDb) : IFooterStatisticsRepository
{
    public async Task SaveVisitsAsync(IReadOnlyList<SiteVisit> visits, CancellationToken cancellationToken)
    {
        if (visits.Count == 0) return;

        // Stable IDs make a retry safe if the previous SQL commit succeeded but its acknowledgement was lost.
        Guid[] ids = visits.Select(visit => visit.VisitId).ToArray();
        HashSet<Guid> existing = (await WithSiteVisitsAsync(() => growthDb.SiteVisits.AsNoTracking()
            .Where(visit => ids.Contains(visit.VisitId))
            .Select(visit => visit.VisitId)
            .ToListAsync(cancellationToken), cancellationToken)).ToHashSet();

        growthDb.SiteVisits.AddRange(visits.Where(visit => !existing.Contains(visit.VisitId)));
        await growthDb.SaveChangesAsync(cancellationToken);
    }

    public async Task<FooterStatisticsCounts> ReadCountsAsync(CancellationToken cancellationToken)
    {
        long registeredUsers = await siteDb.Bots.AsNoTracking().LongCountAsync(cancellationToken);
        Dictionary<string, long> pageHits = await WithSiteVisitsAsync(() => growthDb.SiteVisits.AsNoTracking()
            .Where(visit => !visit.IsAsset)
            // Distinguish URL paths even under a case-insensitive database default collation.
            .GroupBy(visit => EF.Functions.Collate(visit.Path, "Latin1_General_100_BIN2"))
            .Select(group => new { Path = group.Key, Hits = group.LongCount() })
            .ToDictionaryAsync(entry => entry.Path, entry => entry.Hits, StringComparer.Ordinal, cancellationToken), cancellationToken);
        string databaseVersion = await DatabaseSchemaVersion.ReadOrApplyAsync(growthDb, cancellationToken);
        return new FooterStatisticsCounts(registeredUsers, pageHits, databaseVersion);
    }
    // Only a missing-object error from a SiteVisits query triggers DDL. Healthy refreshes do not check schema.
    // Retry the read once; never replay a failed write here.
    private async Task<T> WithSiteVisitsAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken)
    {
        try
        {
            return await read();
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            await GrowthDbContextInitializer.EnsureSiteVisitsCreatedAsync(growthDb, cancellationToken);
            return await read();
        }
    }
}
