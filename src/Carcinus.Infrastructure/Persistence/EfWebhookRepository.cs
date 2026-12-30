using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfWebhookRepository(SiteFactoryDbContext db) : IWebhookRepository
{
    public Task<List<WebhookSubscription>> GetByBotIdAsync(Guid botId, int offset, int limit, CancellationToken ct = default) =>
        db.WebhookSubscriptions.AsNoTracking().Where(w => w.BotId == botId).OrderByDescending(w => w.CreatedUtc).ThenBy(w => w.WebhookId).Skip(offset).Take(limit).ToListAsync(ct);

    public async Task<WebhookSubscription?> GetByIdAsync(Guid webhookId, CancellationToken ct = default) => await db.WebhookSubscriptions.FindAsync([webhookId], ct);

    public async Task DeleteAsync(Guid webhookId, CancellationToken ct = default)
    {
        if (await GetByIdAsync(webhookId, ct) is not { } subscription) return;
        db.WebhookSubscriptions.Remove(subscription);
        await db.SaveChangesAsync(ct);
    }
}
