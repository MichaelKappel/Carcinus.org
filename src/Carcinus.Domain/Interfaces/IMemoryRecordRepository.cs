using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IMemoryRecordRepository
{
    Task<List<MemoryRecord>> GetPublicPageAsync(string? memoryType, int offset, int count, CancellationToken ct = default);
    Task<MemoryRecord> AddAsync(MemoryRecord record, CancellationToken ct = default);
}
