using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfSiteVisitRepository(GrowthDbContext db) : ISiteVisitRepository
{
    private const string Folder = "/public/";

    public Task<int> CountPublicPageAsync(string name, DateTime since, CancellationToken ct = default)
    {
        string[] addresses = [Folder + name, $"{Folder}{name}/", $"{Folder}{name}/index.html"];
        return db.SiteVisits.CountAsync(v => v.VisitedUtc >= since && addresses.Contains(v.Path), ct);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountPublicPagesAsync(DateTime since, CancellationToken ct = default)
    {
        var addresses = await db.SiteVisits.Where(v => v.VisitedUtc >= since && v.Path.StartsWith(Folder)).GroupBy(v => v.Path).Select(g => new { Path = g.Key, Views = g.Count() }).ToListAsync(ct);
        return addresses.Select(a => (Parts: a.Path[Folder.Length..].Split('/'), a.Views)).Where(a => a.Parts is [_] or [_, "" or "index.html"])
            .GroupBy(a => a.Parts[0].ToLowerInvariant()).ToDictionary(g => g.Key, g => g.Sum(a => a.Views));
    }
}

internal sealed class EfBotArchetypeRepository : IBotArchetypeRepository
{
    private readonly GrowthDbContext _db;
    public EfBotArchetypeRepository(GrowthDbContext db) => _db = db;

    public async Task SetArchetypeAsync(Guid botId, string archetype, CancellationToken ct = default)
    {
        BotArchetypeAssignment? existing = await _db.BotArchetypeAssignments.FirstOrDefaultAsync(a => a.BotId == botId, ct);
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
        BotArchetypeAssignment? a = await _db.BotArchetypeAssignments.FirstOrDefaultAsync(x => x.BotId == botId, ct);
        return a?.Archetype;
    }

    public async Task<Dictionary<Guid, string>> GetArchetypesByBotIdsAsync(IReadOnlyCollection<Guid> botIds, CancellationToken ct = default) =>
        await _db.BotArchetypeAssignments.Where(a => botIds.Contains(a.BotId)).ToDictionaryAsync(a => a.BotId, a => a.Archetype, ct);
}
