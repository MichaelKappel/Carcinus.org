using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IUaiHandoffRepository
{
    Task<UaiHandoffRecord> AddAsync(UaiHandoffRecord record, CancellationToken ct = default);
    Task<List<UaiHandoffRecord>> GetByAgentAsync(string sourceId, CancellationToken ct = default);
    Task<UaiHandoffRecord?> GetByIdAsync(Guid handoffId, CancellationToken ct = default);
    Task<List<UaiHandoffRecord>> GetLatestAsync(int count = 20, CancellationToken ct = default);
}
