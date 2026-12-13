using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfMemoryRecordRepository(PersonaDbContext db) : IMemoryRecordRepository
{
    public Task<List<MemoryRecord>> GetPublicPageAsync(string? memoryType, int offset, int count, CancellationToken ct = default) =>
        db.MemoryRecords.AsNoTracking().Where(m => m.IsPublic && m.IsApproved &&
            m.Content.Length <= 50000 && (memoryType == null || m.MemoryType == memoryType))
            .OrderByDescending(m => m.ModifiedUtc).ThenBy(m => m.MemoryId)
            .Skip(Math.Clamp(offset, 0, 10000)).Take(Math.Clamp(count, 1, 21)).ToListAsync(ct);

    public async Task<MemoryRecord> AddAsync(MemoryRecord record, CancellationToken ct = default)
    {
        db.MemoryRecords.Add(record);
        await db.SaveChangesAsync(ct);
        return record;
    }
}
