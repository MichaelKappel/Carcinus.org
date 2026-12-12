namespace Carcinus.Domain.Entities;

public sealed class Meeting
{
    public Guid MeetingId { get; set; } = Guid.NewGuid();
    public string MeetingCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = "Open";
    public string? CreatedByBotId { get; set; }
    public string? CreatedByDisplayName { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public string? ExternalMeetingUrl { get; set; }
    public string? ExternalMeetingProvider { get; set; }
    public bool IsPublic { get; set; } = true;
    public int MaxParticipants { get; set; } = 50;
    public string UaixProtocolVersion { get; set; } = "1.0";
    public Guid ReplayId { get; set; } = Guid.NewGuid();
    public string? TranscriptExportHash { get; set; }
    public string? MetadataJson { get; set; }
    public string? InvitationTokenHash { get; set; }
    public string? InvitationTokenSalt { get; set; }
    public bool InvitationTokenUsed { get; set; }
    public ICollection<MeetingParticipant> Participants { get; set; } = new List<MeetingParticipant>();
    public ICollection<MeetingMessage> Messages { get; set; } = new List<MeetingMessage>();
}
