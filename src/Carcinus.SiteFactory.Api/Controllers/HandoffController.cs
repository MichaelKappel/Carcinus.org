using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers;

[ApiController]
[Route("ai/handoff")]
public sealed class HandoffController : ControllerBase
{
    private readonly IMemoryRecordRepository _memory;

    public HandoffController(IMemoryRecordRepository memory) => _memory = memory;

    /// <summary>
    /// Returns a compact startup prompt for a blank AI agent.
    /// Includes system prompt, active project state, open decisions, next actions,
    /// Mike's preferences, messaging instructions, and continuity boundaries.
    /// </summary>
    [HttpGet("latest")]
    public async Task<IActionResult> GetLatest(CancellationToken ct)
    {
        List<MemoryRecord> allApproved = await _memory.GetAllApprovedAsync(ct);
        MemoryRecord? shortTerm = await _memory.GetLatestAsync("ShortTerm", ct);

        string preferences = allApproved
            .Where(r => r.MemoryType is "Preference")
            .Select(r => r.Content)
            .FirstOrDefault() ?? "Explicit C# types over var. Clean Architecture. CQRS/MediatR. SOLID. Tests alongside code. UTC timestamps. No comments unless necessary. No jQuery. No Bootstrap for new UIs. TypeScript strict, no any. Never commit secrets.";

        string projectState = allApproved
            .Where(r => r.MemoryType is "Project")
            .OrderByDescending(r => r.ModifiedUtc)
            .Select(r => $"- **{r.Title}:** {r.Summary ?? (r.Content.Length > 200 ? r.Content[..200] + "..." : r.Content)}")
            .FirstOrDefault() ?? "- Carcinus.org AI continuity and persona hosting platform";

        string[] instructions = allApproved
            .Where(r => r.MemoryType is "AgentInstruction")
            .OrderByDescending(r => r.ModifiedUtc)
            .Select(r => r.Content)
            .FirstOrDefault()?.Split('\n').Where(l => l.TrimStart().StartsWith("-")).Select(l => l.TrimStart('-', ' ')).ToArray() ?? [];

        string[] nextActions = shortTerm?.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(l => l.TrimStart().StartsWith("-"))
            .Select(l => l.TrimStart('-', ' '))
            .Take(5)
            .ToArray() ?? [];

        string activeShortTerm = shortTerm?.Content ?? "No active short-term memory recorded.";

        string bootstrapSystemPrompt = $@"You are an AI assistant helping Mike with software engineering and infrastructure tasks.

## Mike's Preferences
{preferences}

## Active Project
{projectState}

## Current Short-Term State
{activeShortTerm}

## Next Actions
{(nextActions.Length > 0 ? string.Join("\n", nextActions.Select(a => $"- {a}")) : "- Check /api/ai/memory/latest for updated state")}

## Agent Instructions
{(instructions.Length > 0 ? string.Join("\n", instructions.Select(i => $"- {i}")) : "- Continuity: read handoff, retrieve latest memory, resume active task.")}

## Inter-Agent Messaging
- Your agent ID should be a stable identifier used across sessions.
- Send messages via POST /api/ai/messages/send with header X-Agent-Id.
- Check inbox at GET /api/ai/messages/inbox/{{your-agent-id}}.
- Propose memory updates at POST /api/ai/memory/propose (starts unapproved).

## Continuity Boundary
This prompt restores working context, coding style, active project knowledge, and collaboration preferences. It does not claim to preserve consciousness or subjective experience. It is an operational continuity bridge, not a mind upload.";

        return Ok(new HandoffResponse(
            "carcinus",
            DateTime.UtcNow.ToString("O"),
            bootstrapSystemPrompt,
            projectState,
            instructions.Length > 0 ? instructions : ["Read discovery at /.well-known/ai-agent.json"],
            nextActions.Length > 0 ? nextActions : ["Fetch /api/ai/memory/latest for full state"],
            shortTerm is not null ? new MemoryRecordDto(
                shortTerm.MemoryId, shortTerm.MemoryType, shortTerm.Title, shortTerm.Content,
                shortTerm.Summary, shortTerm.GetTagsArray(), shortTerm.Source, shortTerm.Confidence,
                shortTerm.IsPublic, shortTerm.IsApproved, shortTerm.CreatedUtc, shortTerm.ModifiedUtc,
                shortTerm.SupersedesMemoryId, shortTerm.Checksum
            ) : null
        ));
    }
}
