namespace Carcinus.Application.DTOs;

public sealed record AgentMessageDto(
    Guid MessageId,
    string FromAgentId,
    string ToAgentId,
    Guid? ConversationId,
    Guid? ReplyToMessageId,
    string? Subject,
    string Body,
    string MessageType,
    string? Priority,
    Boolean RequiresUserApproval,
    DateTime CreatedUtc,
    DateTime? ExpiresUtc,
    Boolean WasRead,
    Boolean WasAcknowledged,
    string? PayloadJson
);

public sealed record SendMessageRequest(
    string ToAgentId,
    string Body,
    string? Subject = null,
    string? MessageType = "Request",
    string? Priority = null,
    Boolean RequiresUserApproval = false,
    Guid? ConversationId = null,
    Guid? ReplyToMessageId = null,
    string? PayloadJson = null
);

public sealed record AgentInboxResponse(
    string AgentId,
    int UnreadCount,
    List<AgentMessageDto> Messages
);
