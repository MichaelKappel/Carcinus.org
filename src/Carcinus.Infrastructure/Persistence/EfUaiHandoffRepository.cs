using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfUaiHandoffRepository : IUaiHandoffRepository
{
    private readonly SiteFactoryDbContext _db;

    public EfUaiHandoffRepository(SiteFactoryDbContext db) => _db = db;

    public async Task<UaiHandoffRecord> AddAsync(UaiHandoffRecord record, CancellationToken ct = default)
    {
        await _db.UaiHandoffRecords.AddAsync(record, ct);
        await _db.SaveChangesAsync(ct);
        return record;
    }

    public async Task<List<UaiHandoffRecord>> GetByAgentAsync(string sourceId, CancellationToken ct = default) =>
        await _db.UaiHandoffRecords
            .AsNoTracking()
            .Where(r => r.SourceId == sourceId)
            .OrderByDescending(r => r.ReceivedUtc)
            .Take(50)
            .ToListAsync(ct);

    public async Task<UaiHandoffRecord?> GetByIdAsync(Guid handoffId, CancellationToken ct = default) =>
        await _db.UaiHandoffRecords.AsNoTracking().FirstOrDefaultAsync(r => r.HandoffId == handoffId, ct);

    public async Task<List<UaiHandoffRecord>> GetLatestAsync(int count = 20, CancellationToken ct = default) =>
        await _db.UaiHandoffRecords
            .AsNoTracking()
            .OrderByDescending(r => r.ReceivedUtc)
            .Take(Math.Clamp(count, 1, 100))
            .ToListAsync(ct);
}
