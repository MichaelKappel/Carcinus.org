using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfWebhookRepository : IWebhookRepository
{
    private readonly SiteFactoryDbContext _db;

    public EfWebhookRepository(SiteFactoryDbContext db) => _db = db;

    public async Task AddAsync(WebhookSubscription subscription, CancellationToken ct = default)
    {
        _db.WebhookSubscriptions.Add(subscription);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<WebhookSubscription>> GetByBotIdAsync(Guid botId, CancellationToken ct = default, int offset = 0, int limit = 50) =>
        await _db.WebhookSubscriptions
            .Where(w => w.BotId == botId)
            .OrderByDescending(w => w.CreatedUtc).ThenBy(w => w.WebhookId)
            .Skip(offset).Take(limit).ToListAsync(ct);

    public async Task<List<WebhookSubscription>> GetActiveByEventAsync(string eventType, CancellationToken ct = default) =>
        await _db.WebhookSubscriptions
            .Where(w => w.IsActive && w.EventTypes.Contains(eventType))
            .ToListAsync(ct);

    public async Task<WebhookSubscription?> GetByIdAsync(Guid webhookId, CancellationToken ct = default) =>
        await _db.WebhookSubscriptions.FindAsync([webhookId], ct);

    public async Task UpdateAsync(WebhookSubscription subscription, CancellationToken ct = default)
    {
        _db.WebhookSubscriptions.Update(subscription);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid webhookId, CancellationToken ct = default)
    {
        var sub = await _db.WebhookSubscriptions.FindAsync([webhookId], ct);
        if (sub is not null)
        {
            _db.WebhookSubscriptions.Remove(sub);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task AddDeliveryAttemptAsync(WebhookDeliveryAttempt attempt, CancellationToken ct = default)
    {
        _db.WebhookDeliveryAttempts.Add(attempt);
        await _db.SaveChangesAsync(ct);
    }
}
