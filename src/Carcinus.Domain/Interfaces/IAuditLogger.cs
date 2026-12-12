using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IAuditLogger
{
    Task LogAsync(AuditEntry entry, CancellationToken ct = default);
    Task<List<AuditEntry>> GetByEntityAsync(string entityType, string entityId, CancellationToken ct = default);
}
