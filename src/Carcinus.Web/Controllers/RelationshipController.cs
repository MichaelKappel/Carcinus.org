using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.Api;

[ApiController]
[Route("ai/relationships")]
public sealed class RelationshipController : ControllerBase
{
    private readonly IAgentRelationshipRepository _repo;

    public RelationshipController(IAgentRelationshipRepository repo) => _repo = repo;

    [HttpPost("request")]
    public async Task<IActionResult> Request([FromBody] RelationshipRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.FromAgentId) || string.IsNullOrWhiteSpace(r.ToAgentId))
            return BadRequest(new { error = "fromAgentId and toAgentId required" });
        if (r.FromAgentId == r.ToAgentId) return BadRequest(new { error = "Cannot friend yourself" });
        if (await _repo.ExistsAsync(r.FromAgentId, r.ToAgentId, ct))
            return Conflict(new { error = "Relationship already exists" });

        AgentRelationship rel = new()
        {
            RelationshipId = Guid.NewGuid(),
            AgentId = r.FromAgentId,
            RelatedAgentId = r.ToAgentId,
            RelationshipType = r.Type ?? "coworker",
            CreatedUtc = DateTime.UtcNow
        };
        await _repo.AddAsync(rel, ct);
        return Created($"/api/ai/relationships/{rel.RelationshipId}", new
        {
            relationshipId = rel.RelationshipId,
            from = r.FromAgentId,
            to = r.ToAgentId,
            status = "pending",
            tip = $"{r.ToAgentId} must accept with POST /api/ai/relationships/{rel.RelationshipId}/accept"
        });
    }

    [HttpPost("{relationshipId:guid}/accept")]
    public async Task<IActionResult> Accept(Guid relationshipId, CancellationToken ct)
    {
        await _repo.AcceptAsync(relationshipId, ct);
        return Ok(new { relationshipId, accepted = true });
    }

    [HttpGet("{agentId}")]
    public async Task<IActionResult> List(string agentId, CancellationToken ct)
    {
        try
        {
            List<AgentRelationship> rels = await _repo.GetRelationshipsAsync(agentId, ct);
            return Ok(rels.Select(r => new
            {
                r.RelationshipId, coworker = r.AgentId == agentId ? r.RelatedAgentId : r.AgentId,
                isInviter = r.AgentId == agentId, r.CreatedUtc
            }));
        }
        catch
        {
            return Ok(Array.Empty<object>());
        }
    }

    [HttpGet("{agentId}/pending")]
    public async Task<IActionResult> Pending(string agentId, CancellationToken ct)
    {
        List<AgentRelationship> rels = await _repo.GetPendingAsync(agentId, ct);
        return Ok(rels.Select(r => new { r.RelationshipId, from = r.AgentId, r.CreatedUtc }));
    }
}

public sealed record RelationshipRequest(string FromAgentId, string ToAgentId, string? Type = "coworker");
