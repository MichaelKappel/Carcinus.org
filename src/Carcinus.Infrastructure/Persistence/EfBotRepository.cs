using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfBotRepository : IBotRepository
{
    private readonly SiteFactoryDbContext _db;

    public EfBotRepository(SiteFactoryDbContext db) => _db = db;

    public async Task<Bot?> GetByBotNameAsync(string botName, CancellationToken ct = default) =>
        await _db.Bots.AsNoTracking().FirstOrDefaultAsync(b => b.BotName == botName, ct);

    public async Task<Bot?> GetByIdAsync(Guid botId, CancellationToken ct = default) =>
        await _db.Bots.FindAsync([botId], ct);

    public async Task<bool> ExistsAsync(string botName, CancellationToken ct = default) =>
        await _db.Bots.AnyAsync(b => b.BotName == botName, ct);

    public async Task AddAsync(Bot bot, CancellationToken ct = default)
    {
        await _db.Bots.AddAsync(bot, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Bot bot, CancellationToken ct = default)
    {
        _db.Bots.Update(bot);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<bool> TryRotateTokenAsync(Bot expected, string hash, string salt, DateTime updatedUtc, CancellationToken ct = default)
    {
        // SQL Server defaults may compare case-insensitively. Credential state must match exactly.
        var count = await _db.Bots.Where(b => b.BotId == expected.BotId &&
            EF.Functions.Collate(b.WriteTokenHash, "Latin1_General_100_BIN2") == expected.WriteTokenHash &&
            EF.Functions.Collate(b.WriteTokenSalt, "Latin1_General_100_BIN2") == expected.WriteTokenSalt &&
            EF.Functions.Collate(b.ContactEmail!, "Latin1_General_100_BIN2") == expected.ContactEmail)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.WriteTokenHash, hash)
                .SetProperty(b => b.WriteTokenSalt, salt)
                .SetProperty(b => b.UpdatedUtc, updatedUtc), ct);
        return count == 1;
    }

    public async Task DeleteAsync(Bot bot, CancellationToken ct = default)
    {
        _db.Bots.Remove(bot);
        await _db.SaveChangesAsync(ct);
    }
}
