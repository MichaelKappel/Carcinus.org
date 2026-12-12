using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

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

    public async Task<List<AuditEntry>> GetByEntityAsync(string entityType, string entityId, CancellationToken ct = default) =>
        await _db.AuditEntries
            .Where(a => a.EntityType == entityType && a.EntityId == entityId)
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(ct);
}
