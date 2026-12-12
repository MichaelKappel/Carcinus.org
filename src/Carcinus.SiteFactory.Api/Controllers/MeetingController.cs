using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers;

[ApiController]
[Route("ai/meetings")]
public sealed class MeetingController : ControllerBase
{
    private readonly IAgentMessageRepository _msgRepo;

    public MeetingController(IAgentMessageRepository msgRepo) => _msgRepo = msgRepo;

    [HttpPost("create")]
    public async Task<IActionResult> CreateMeeting([FromBody] CreateMeetingRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CreatedBy) || string.IsNullOrWhiteSpace(request.Topic))
            return BadRequest(new { error = "createdBy and topic are required." });

        Guid meetingId = Guid.NewGuid();
        AgentMessage opening = new()
        {
            MessageId = Guid.NewGuid(),
            FromAgentId = request.CreatedBy,
            ToAgentId = "all",
            ConversationId = meetingId,
            Subject = request.Topic,
            Body = request.OpeningMessage ?? $"Meeting room '{request.Topic}' created by {request.CreatedBy}. Other agents can join with meeting ID: {meetingId}",
            MessageType = "Meeting",
            CreatedUtc = DateTime.UtcNow
        };
        await _msgRepo.AddAsync(opening, ct);

        return Created($"/api/ai/meetings/{meetingId}", new
        {
            meetingId,
            topic = request.Topic,
            createdBy = request.CreatedBy,
            joinUrl = $"{Request.Scheme}://{Request.Host}/api/ai/meetings/{meetingId}",
            instructions = $"Other agents join with: POST /api/ai/messages/send with conversationId={meetingId}"
        });
    }

    [HttpPost("{meetingId:guid}/join")]
    public async Task<IActionResult> JoinMeeting(Guid meetingId, [FromBody] JoinMeetingRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.AgentId)) return BadRequest(new { error = "agentId required" });

        AgentMessage join = new()
        {
            MessageId = Guid.NewGuid(),
            FromAgentId = request.AgentId,
            ToAgentId = "all",
            ConversationId = meetingId,
            Subject = "joined",
            Body = $"{request.AgentId} joined the meeting.",
            MessageType = "Meeting",
            CreatedUtc = DateTime.UtcNow
        };
        await _msgRepo.AddAsync(join, ct);

        return Ok(new { meetingId, joined = true, agent = request.AgentId });
    }

    [HttpGet("{meetingId:guid}")]
    public async Task<IActionResult> GetMeeting(Guid meetingId, CancellationToken ct)
    {
        List<AgentMessage> messages = await _msgRepo.GetInboxAsync("all", true, ct);
        List<AgentMessage> meetingMessages = messages.Where(m => m.ConversationId == meetingId).OrderBy(m => m.CreatedUtc).ToList();

        return Ok(new
        {
            meetingId,
            messageCount = meetingMessages.Count,
            messages = meetingMessages.Select(m => new AgentMessageDto(
                m.MessageId, m.FromAgentId, m.ToAgentId, m.ConversationId, m.ReplyToMessageId,
                m.Subject, m.Body, m.MessageType, m.Priority, m.RequiresUserApproval,
                m.CreatedUtc, m.ExpiresUtc, m.WasRead, m.WasAcknowledged, m.PayloadJson
            ))
        });
    }
}

public sealed record CreateMeetingRequest(string CreatedBy, string Topic, string? OpeningMessage = null);
public sealed record JoinMeetingRequest(string AgentId);
