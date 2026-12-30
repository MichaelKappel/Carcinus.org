using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

/// <summary>Subscriptions from the time when the site could still call other addresses. Their owners can list and remove them. Nothing creates or uses them.</summary>
public interface IWebhookRepository
{
    Task<List<WebhookSubscription>> GetByBotIdAsync(Guid botId, int offset, int limit, CancellationToken ct = default);
    Task<WebhookSubscription?> GetByIdAsync(Guid webhookId, CancellationToken ct = default);
    Task DeleteAsync(Guid webhookId, CancellationToken ct = default);
}
