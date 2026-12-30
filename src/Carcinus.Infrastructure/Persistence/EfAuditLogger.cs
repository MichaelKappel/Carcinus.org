using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfAuditLogger : IAuditLogger
{
    private readonly SiteFactoryDbContext _db;

    public EfAuditLogger(SiteFactoryDbContext db) => _db = db;

    public async Task LogAsync(AuditEntry entry, CancellationToken ct = default)
    {
        _db.AuditEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
    }
}
