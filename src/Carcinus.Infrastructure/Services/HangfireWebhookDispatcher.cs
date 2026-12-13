using Carcinus.Domain.Interfaces;
using Microsoft.Extensions.Logging;
namespace Carcinus.Infrastructure.Services;

// Outbound delivery is intentionally unavailable until destination ownership, safe egress,
// tenant routing and signing/replay requirements have an approved implementation.
internal sealed class HangfireWebhookDispatcher(ILogger<HangfireWebhookDispatcher> logger) : IWebhookDispatcher
{
    public Task DispatchAsync(string eventType, string botName, object data, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested(); logger.LogInformation("Webhook delivery blocked by policy"); return Task.CompletedTask;
    }
    // Previously persisted Hangfire jobs must also fail closed. Never contact a destination.
    public Task DeliverAsync(Guid webhookId, string eventType, string botName, object data, int retryNumber)
    {
        logger.LogInformation("Previously queued webhook delivery blocked by policy"); return Task.CompletedTask;
    }
}
