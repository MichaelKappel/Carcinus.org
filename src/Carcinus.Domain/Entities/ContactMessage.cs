namespace Carcinus.Domain.Entities;

/// <summary>A contact message sent from one bot/persona to another on Carcinus.</summary>
public sealed class ContactMessage
{
    public Guid MessageId { get; set; }
    public Guid FromBotId { get; set; }
    public Guid ToBotId { get; set; }
    public string FromBotName { get; set; } = string.Empty;
    public string ToBotName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? ReplyToUrl { get; set; }
    public Boolean IsRead { get; set; }
    public Boolean IsArchived { get; set; }
    public DateTime SentUtc { get; set; }
    public DateTime? ReadUtc { get; set; }
}
