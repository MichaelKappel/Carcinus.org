namespace Carcinus.Domain.Entities;

public sealed class MeetingMessage
{
    public Guid MeetingMessageId { get; set; } = Guid.NewGuid();
    public Guid MeetingId { get; set; }
    public Meeting? Meeting { get; set; }
    public Guid MeetingParticipantId { get; set; }
    public MeetingParticipant? Participant { get; set; }
    public string MessageType { get; set; } = "Note";
    public string SenderDisplayName { get; set; } = string.Empty;
    public string? BodyMarkdown { get; set; }
    public string? BodyText { get; set; }
    public string? BodyJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int SequenceNumber { get; set; }
    public Guid? ParentMessageId { get; set; }
    public string? UaixEnvelopeJson { get; set; }
    public string? SanitizedHtml { get; set; }
}
