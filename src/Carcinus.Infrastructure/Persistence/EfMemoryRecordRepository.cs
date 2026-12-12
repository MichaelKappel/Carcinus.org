using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfMemoryRecordRepository : IMemoryRecordRepository
{
    private readonly PersonaDbContext _db;

    public EfMemoryRecordRepository(PersonaDbContext db) => _db = db;

    public async Task<MemoryRecord?> GetByIdAsync(Guid memoryId, CancellationToken ct = default) =>
        await _db.MemoryRecords.FindAsync([memoryId], ct);

    public async Task<MemoryRecord?> GetLatestAsync(string memoryType, CancellationToken ct = default) =>
        await _db.MemoryRecords
            .Where(m => m.MemoryType == memoryType && m.IsApproved)
            .OrderByDescending(m => m.ModifiedUtc)
            .FirstOrDefaultAsync(ct);

    public async Task<List<MemoryRecord>> GetByTypeAsync(string memoryType, CancellationToken ct = default) =>
        await _db.MemoryRecords
            .Where(m => m.MemoryType == memoryType && m.IsApproved)
            .OrderByDescending(m => m.ModifiedUtc)
            .ToListAsync(ct);

    public async Task<List<MemoryRecord>> GetPublicAsync(CancellationToken ct = default) =>
        await _db.MemoryRecords
            .Where(m => m.IsPublic && m.IsApproved)
            .OrderByDescending(m => m.ModifiedUtc)
            .ToListAsync(ct);

    public async Task<MemoryRecord> AddAsync(MemoryRecord record, CancellationToken ct = default)
    {
        _db.MemoryRecords.Add(record);
        await _db.SaveChangesAsync(ct);
        return record;
    }

    public async Task UpdateAsync(MemoryRecord record, CancellationToken ct = default)
    {
        _db.MemoryRecords.Update(record);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<MemoryRecord?> GetLatestCombinedAsync(CancellationToken ct = default) =>
        await _db.MemoryRecords
            .Where(m => m.IsApproved)
            .OrderByDescending(m => m.ModifiedUtc)
            .FirstOrDefaultAsync(ct);

    public async Task<List<MemoryRecord>> GetAllApprovedAsync(CancellationToken ct = default) =>
        await _db.MemoryRecords
            .Where(m => m.IsApproved)
            .OrderByDescending(m => m.ModifiedUtc)
            .ToListAsync(ct);
}
