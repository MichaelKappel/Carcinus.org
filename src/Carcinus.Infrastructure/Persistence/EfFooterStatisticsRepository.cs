using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfFooterStatisticsRepository(SiteFactoryDbContext siteDb, GrowthDbContext growthDb) : IFooterStatisticsRepository
{
    public async Task SaveVisitsAsync(IReadOnlyList<SiteVisit> visits, CancellationToken ct)
    {
        if (visits.Count == 0) return;

        // Stable IDs make a retry safe if the previous SQL commit succeeded but its acknowledgement was lost.
        Guid[] ids = [.. visits.Select(visit => visit.VisitId)];
        HashSet<Guid> existing = (await WithSiteVisitsAsync(() => growthDb.SiteVisits.Where(visit => ids.Contains(visit.VisitId)).Select(visit => visit.VisitId).ToListAsync(ct), ct)).ToHashSet();
        growthDb.SiteVisits.AddRange(visits.Where(visit => !existing.Contains(visit.VisitId)));
        await growthDb.SaveChangesAsync(ct);
    }

    public async Task<FooterStatisticsCounts> ReadCountsAsync(CancellationToken ct) =>
        new(await siteDb.Bots.LongCountAsync(ct), await DatabaseSchemaVersion.ReadOrApplyAsync(growthDb, ct));

    public async Task<IReadOnlyDictionary<string, long>> CountVisitsAsync(CancellationToken ct) =>
        await WithSiteVisitsAsync(() => growthDb.SiteVisits.Where(visit => !visit.IsAsset)
            // Distinguish URL paths even under a case-insensitive database default collation.
            .GroupBy(visit => EF.Functions.Collate(visit.Path, "Latin1_General_100_BIN2"))
            .Select(group => new { Path = group.Key, Hits = group.LongCount() })
            .ToDictionaryAsync(entry => entry.Path, entry => entry.Hits, StringComparer.Ordinal, ct), ct);

    // Only a missing-object error from a SiteVisits query triggers DDL. Healthy refreshes do not check schema.
    // Retry the read once; never replay a failed write here.
    private async Task<T> WithSiteVisitsAsync<T>(Func<Task<T>> read, CancellationToken ct)
    {
        try
        {
            return await read();
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            await GrowthDbContextInitializer.EnsureSiteVisitsCreatedAsync(growthDb, ct);
            return await read();
        }
    }
}
