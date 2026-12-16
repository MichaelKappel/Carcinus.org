using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfSiteRepository : ISiteRepository
{
    private readonly SiteFactoryDbContext _db;

    public EfSiteRepository(SiteFactoryDbContext db) => _db = db;

    public async Task<Site?> GetByBotNameAsync(string botName, CancellationToken ct = default) =>
        await _db.Sites
            .AsNoTracking()
            .Include(s => s.Bot)
            .FirstOrDefaultAsync(s => s.Bot!.BotName == botName, ct);

    public async Task<Site?> GetByIdAsync(Guid siteId, CancellationToken ct = default) =>
        await _db.Sites.AsNoTracking().Include(s => s.Bot).FirstOrDefaultAsync(s => s.SiteId == siteId, ct);

    public Task<bool> HasCurrentSiteAsync(Guid botId, CancellationToken ct = default) =>
        _db.Sites.AnyAsync(s => s.BotId == botId, ct);

    public async Task<List<Site>> GetOwnedAsync(Guid botId, CancellationToken ct = default) =>
        await _db.Sites.AsNoTracking().Where(s => s.BotId == botId).OrderBy(s => s.SiteId).ToListAsync(ct);

    public async Task<List<Site>> GetAllAsync(CancellationToken ct = default) =>
        await _db.Sites.AsNoTracking().Include(s => s.Bot).OrderByDescending(s => s.UpdatedUtc).ToListAsync(ct);

    public async Task<List<Site>> GetPublishedAsync(CancellationToken ct = default) =>
        await _db.Sites.AsNoTracking().Include(s => s.Bot).Where(s => s.IsPublished && s.Bot != null && !_db.Sites.Any(other => other.BotId == s.BotId && other.SiteId != s.SiteId)).OrderByDescending(s => s.UpdatedUtc).ToListAsync(ct);

    public async Task AddAsync(Site site, CancellationToken ct = default)
    {
        await _db.Sites.AddAsync(site, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Site site, CancellationToken ct = default)
    {
        // Reads are detached and may include a Bot. Never attach that graph or write its credentials.
        Site current = await CurrentSiteAsync(site, ct);
        _db.Entry(current).CurrentValues.SetValues(site);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Site site, CancellationToken ct = default)
    {
        _db.Sites.Remove(await CurrentSiteAsync(site, ct));
        await _db.SaveChangesAsync(ct);
    }

    private async Task<Site> CurrentSiteAsync(Site snapshot, CancellationToken ct)
    {
        Site? current = await _db.Sites.FindAsync([snapshot.SiteId], ct);
        if (current is null || current.BotId != snapshot.BotId)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFound);
        return current;
    }

    public async Task<Site?> GetVersionAtTimestampAsync(Guid siteId, DateTime timestamp, CancellationToken ct = default)
    {
        return await _db.Sites
            .FromSqlRaw("SELECT * FROM Sites FOR SYSTEM_TIME AS OF {0} WHERE SiteId = {1}", timestamp, siteId)
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);
    }
}
