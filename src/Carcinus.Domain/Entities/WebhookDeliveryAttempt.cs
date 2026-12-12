namespace Carcinus.Domain.Entities;

public sealed class WebhookDeliveryAttempt
{
    public Guid AttemptId { get; set; }
    public Guid WebhookId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public int RetryNumber { get; set; }
    public DateTime TimestampUtc { get; set; }
    public bool Succeeded { get; set; }
}
