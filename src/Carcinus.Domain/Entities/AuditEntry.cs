namespace Carcinus.Domain.Entities;

public sealed class AuditEntry
{
    public Guid AuditId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? ActorId { get; set; }
    public string? ActorType { get; set; }
    public string? PreviousState { get; set; }
    public string? NewState { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime Timestamp { get; set; }
}
