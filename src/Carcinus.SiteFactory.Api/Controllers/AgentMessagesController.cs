using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers;

[ApiController]
[Route("ai/messages")]
public sealed class AgentMessagesController : ControllerBase
{
    private readonly IAgentMessageRepository _msgRepo;

    public AgentMessagesController(IAgentMessageRepository msgRepo) => _msgRepo = msgRepo;

    [HttpGet("inbox/{agentId}")]
    public async Task<IActionResult> GetInbox(string agentId, [FromQuery] bool includeRead = false, CancellationToken ct = default)
    {
        List<AgentMessage> messages = await _msgRepo.GetInboxAsync(agentId, includeRead, ct);
        int unread = await _msgRepo.GetUnreadCountAsync(agentId, ct);
        return Ok(new AgentInboxResponse(agentId, unread, messages.Select(Map).ToList()));
    }

    [HttpPost("send")]
    public async Task<IActionResult> Send([FromBody] SendMessageRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ToAgentId) || string.IsNullOrWhiteSpace(request.Body))
            return BadRequest(new { error = "toAgentId and body are required." });

        AgentMessage msg = new()
        {
            MessageId = Guid.NewGuid(),
            FromAgentId = Request.Headers["X-Agent-Id"].FirstOrDefault() ?? "unknown",
            ToAgentId = request.ToAgentId,
            ConversationId = request.ConversationId ?? Guid.NewGuid(),
            ReplyToMessageId = request.ReplyToMessageId,
            Subject = request.Subject,
            Body = request.Body,
            MessageType = request.MessageType ?? "Request",
            Priority = request.Priority,
            RequiresUserApproval = request.RequiresUserApproval,
            CreatedUtc = DateTime.UtcNow,
            PayloadJson = request.PayloadJson
        };

        await _msgRepo.AddAsync(msg, ct);
        return Created($"/api/ai/messages/{msg.MessageId}", Map(msg));
    }

    [HttpPost("acknowledge")]
    public async Task<IActionResult> Acknowledge([FromBody] AcknowledgeRequest request, CancellationToken ct)
    {
        await _msgRepo.MarkAsAcknowledgedAsync(request.MessageId, ct);
        return Ok(new { messageId = request.MessageId, acknowledged = true });
    }

    [HttpGet("{messageId:guid}")]
    public async Task<IActionResult> GetById(Guid messageId, CancellationToken ct)
    {
        AgentMessage? msg = await _msgRepo.GetByIdAsync(messageId, ct);
        if (msg is null) return NotFound();
        await _msgRepo.MarkAsReadAsync(messageId, ct);
        return Ok(Map(msg));
    }

    private static AgentMessageDto Map(AgentMessage m) => new(
        m.MessageId, m.FromAgentId, m.ToAgentId, m.ConversationId, m.ReplyToMessageId,
        m.Subject, m.Body, m.MessageType, m.Priority, m.RequiresUserApproval,
        m.CreatedUtc, m.ExpiresUtc, m.WasRead, m.WasAcknowledged, m.PayloadJson
    );
}

public sealed record AcknowledgeRequest(Guid MessageId);
