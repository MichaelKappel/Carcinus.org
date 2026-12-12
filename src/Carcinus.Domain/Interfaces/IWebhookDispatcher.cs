namespace Carcinus.Domain.Interfaces;

public interface IWebhookDispatcher
{
    Task DispatchAsync(string eventType, string botName, object data, CancellationToken ct = default);
}
