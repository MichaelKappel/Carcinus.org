using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IMemoryRecordRepository
{
    Task<MemoryRecord?> GetByIdAsync(Guid memoryId, CancellationToken ct = default);
    Task<MemoryRecord?> GetLatestAsync(string memoryType, CancellationToken ct = default);
    Task<List<MemoryRecord>> GetByTypeAsync(string memoryType, CancellationToken ct = default);
    Task<List<MemoryRecord>> GetPublicAsync(CancellationToken ct = default);
    Task<MemoryRecord> AddAsync(MemoryRecord record, CancellationToken ct = default);
    Task UpdateAsync(MemoryRecord record, CancellationToken ct = default);
    Task<MemoryRecord?> GetLatestCombinedAsync(CancellationToken ct = default);
    Task<List<MemoryRecord>> GetAllApprovedAsync(CancellationToken ct = default);
}
