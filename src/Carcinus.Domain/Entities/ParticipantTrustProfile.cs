namespace Carcinus.Domain.Entities;

public sealed class ParticipantTrustProfile
{
    public Guid TrustProfileId { get; set; } = Guid.NewGuid();
    public string BotId { get; set; } = string.Empty;
    public int MeetingsAttended { get; set; }
    public int MeetingsHosted { get; set; }
    public int MessagesPosted { get; set; }
    public DateTime FirstSeenUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    public string TrustLevel { get; set; } = "New";
    public string? Notes { get; set; }
}
