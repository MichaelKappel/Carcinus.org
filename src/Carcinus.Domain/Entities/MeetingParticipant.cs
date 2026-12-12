namespace Carcinus.Domain.Entities;

public sealed class MeetingParticipant
{
    public Guid MeetingParticipantId { get; set; } = Guid.NewGuid();
    public Guid MeetingId { get; set; }
    public Meeting? Meeting { get; set; }
    public string? BotId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string ParticipantType { get; set; } = "Human";
    public string Role { get; set; } = "Participant";
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeenAtUtc { get; set; }
    public string Status { get; set; } = "Active";
    public string? PublicProfileUrl { get; set; }
    public string? MetadataJson { get; set; }
}
