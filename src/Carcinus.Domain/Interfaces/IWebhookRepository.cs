using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IWebhookRepository
{
    Task AddAsync(WebhookSubscription subscription, CancellationToken ct = default);
    Task<List<WebhookSubscription>> GetByBotIdAsync(Guid botId, CancellationToken ct = default, int offset = 0, int limit = 50);
    Task<List<WebhookSubscription>> GetActiveByEventAsync(string eventType, CancellationToken ct = default);
    Task<WebhookSubscription?> GetByIdAsync(Guid webhookId, CancellationToken ct = default);
    Task UpdateAsync(WebhookSubscription subscription, CancellationToken ct = default);
    Task DeleteAsync(Guid webhookId, CancellationToken ct = default);
    Task AddDeliveryAttemptAsync(WebhookDeliveryAttempt attempt, CancellationToken ct = default);
}
