using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfSiteVisitRepository : ISiteVisitRepository
{
    private readonly GrowthDbContext _db;
    public EfSiteVisitRepository(GrowthDbContext db) => _db = db;

    public async Task AddAsync(SiteVisit visit, CancellationToken ct = default)
    {
        _db.SiteVisits.Add(visit);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<int> CountByBotIdAsync(Guid botId, DateTime since, CancellationToken ct = default) =>
        await _db.SiteVisits.CountAsync(v => v.BotId == botId && v.VisitedUtc >= since && !v.IsAsset, ct);

    public async Task<int> CountUniqueReferrersAsync(Guid botId, CancellationToken ct = default) =>
        await _db.SiteVisits
            .Where(v => v.BotId == botId && !string.IsNullOrWhiteSpace(v.ReferrerDomain) && !v.IsAsset)
            .Select(v => v.ReferrerDomain)
            .Distinct()
            .CountAsync(ct);
}

internal sealed class EfBotLifecycleEventRepository : IBotLifecycleEventRepository
{
    private readonly GrowthDbContext _db;
    public EfBotLifecycleEventRepository(GrowthDbContext db) => _db = db;

    public async Task AddAsync(BotLifecycleEvent e, CancellationToken ct = default)
    {
        _db.BotLifecycleEvents.Add(e);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<BotLifecycleEvent>> GetByBotIdAsync(Guid botId, CancellationToken ct = default) =>
        await _db.BotLifecycleEvents
            .Where(e => e.BotId == botId)
            .OrderByDescending(e => e.CreatedUtc)
            .ToListAsync(ct);
}

internal sealed class EfBotArchetypeRepository : IBotArchetypeRepository
{
    private readonly GrowthDbContext _db;
    public EfBotArchetypeRepository(GrowthDbContext db) => _db = db;

    public async Task SetArchetypeAsync(Guid botId, string archetype, CancellationToken ct = default)
    {
        var existing = await _db.BotArchetypeAssignments.FirstOrDefaultAsync(a => a.BotId == botId, ct);
        if (existing is not null)
        {
            existing.Archetype = archetype;
            existing.AssignedUtc = DateTime.UtcNow;
        }
        else
        {
            _db.BotArchetypeAssignments.Add(new BotArchetypeAssignment
            {
                ArchetypeId = Guid.NewGuid(),
                BotId = botId,
                Archetype = archetype,
                AssignedUtc = DateTime.UtcNow
            });
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task<string?> GetArchetypeAsync(Guid botId, CancellationToken ct = default)
    {
        var a = await _db.BotArchetypeAssignments.FirstOrDefaultAsync(x => x.BotId == botId, ct);
        return a?.Archetype;
    }

    public async Task<Dictionary<Guid, string>> GetArchetypesByBotIdsAsync(IEnumerable<Guid> botIds, CancellationToken ct = default)
    {
        var ids = botIds.ToHashSet();
        return await _db.BotArchetypeAssignments
            .Where(a => ids.Contains(a.BotId))
            .ToDictionaryAsync(a => a.BotId, a => a.Archetype, ct);
    }
}
