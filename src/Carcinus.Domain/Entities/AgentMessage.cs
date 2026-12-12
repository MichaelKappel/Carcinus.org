namespace Carcinus.Domain.Entities;

/// <summary>
/// An inter-agent message for the Carcinus agent relay system.
/// Supports request/response, memory proposals, handoff, and status messages.
/// </summary>
public sealed class AgentMessage
{
    public Guid MessageId { get; set; }
    public string FromAgentId { get; set; } = string.Empty;
    public string ToAgentId { get; set; } = string.Empty;
    public Guid? ConversationId { get; set; }
    public Guid? ReplyToMessageId { get; set; }
    public string? Subject { get; set; }
    public string Body { get; set; } = string.Empty;
    public string MessageType { get; set; } = "Request";
    public string? Priority { get; set; }
    public Boolean RequiresUserApproval { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ExpiresUtc { get; set; }
    public Boolean WasRead { get; set; }
    public Boolean WasAcknowledged { get; set; }
    public string? PayloadJson { get; set; }
    public string? Signature { get; set; }
}
