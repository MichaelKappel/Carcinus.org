namespace Carcinus.Domain.Entities;

public sealed class UaiHandoffRecord
{
    public Guid HandoffId { get; set; } = Guid.NewGuid();
    public string SourceType { get; set; } = "agent";
    public string SourceId { get; set; } = string.Empty;
    public string? SourceUri { get; set; }
    public string? TargetId { get; set; }
    public string Profile { get; set; } = string.Empty;
    public string? MessageId { get; set; }
    public string? ConversationId { get; set; }
    public string EnvelopeJson { get; set; } = string.Empty;
    public string? BodySummary { get; set; }
    public string TrustChannel { get; set; } = "public-web";
    public string TrustScheme { get; set; } = "unsigned";
    public string VerificationStatus { get; set; } = "unsigned";
    public string? VerificationDetail { get; set; }
    public DateTime ReceivedUtc { get; set; } = DateTime.UtcNow;
}
