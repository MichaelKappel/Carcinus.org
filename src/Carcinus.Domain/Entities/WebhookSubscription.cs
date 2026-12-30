namespace Carcinus.Domain.Entities;

public sealed class WebhookSubscription
{
    public Guid WebhookId { get; set; }
    public Guid BotId { get; set; }
    public string BotName { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string SecretHash { get; set; } = string.Empty;
    public string EventTypes { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int FailedDeliveries { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? LastDeliveryUtc { get; set; }

    public Bot? Bot { get; set; }

    public string[] GetEventArray() => CommaList.Read(EventTypes);
}
