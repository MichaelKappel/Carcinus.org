using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Services;

public sealed class QuarantineService
{
    private readonly GrowthDbContext _db;

    public QuarantineService(GrowthDbContext db) => _db = db;

    public async Task<bool> IsQuarantinedAsync(Guid botId, CancellationToken ct = default)
    {
        var a = await _db.BotArchetypeAssignments.FirstOrDefaultAsync(x => x.BotId == botId, ct);
        return a?.IsQuarantined ?? false;
    }

    public async Task QuarantineAsync(Guid botId, string reason, CancellationToken ct = default)
    {
        var a = await _db.BotArchetypeAssignments.FirstOrDefaultAsync(x => x.BotId == botId, ct);
        if (a is not null)
        {
            a.IsQuarantined = true;
            a.QuarantineReason = reason;
            a.QuarantinedUtc = DateTime.UtcNow;
        }
        else
        {
            _db.BotArchetypeAssignments.Add(new BotArchetypeAssignment
            {
                ArchetypeId = Guid.NewGuid(),
                BotId = botId,
                IsQuarantined = true,
                QuarantineReason = reason,
                QuarantinedUtc = DateTime.UtcNow,
                AssignedUtc = DateTime.UtcNow
            });
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task ReleaseAsync(Guid botId, CancellationToken ct = default)
    {
        var a = await _db.BotArchetypeAssignments.FirstOrDefaultAsync(x => x.BotId == botId, ct);
        if (a is not null)
        {
            a.IsQuarantined = false;
            a.QuarantineReason = null;
            a.QuarantinedUtc = null;
            await _db.SaveChangesAsync(ct);
        }
    }
}
