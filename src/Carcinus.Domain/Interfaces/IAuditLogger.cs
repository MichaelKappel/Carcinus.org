using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IAuditLogger
{
    Task LogAsync(AuditEntry entry, CancellationToken ct = default);
}
