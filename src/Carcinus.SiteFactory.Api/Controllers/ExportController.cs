using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers;

[ApiController]
[Route("ai/export")]
public sealed class ExportController : ControllerBase
{
    private readonly IMemoryRecordRepository _memory;
    private readonly IAgentMessageRepository _messages;

    public ExportController(IMemoryRecordRepository memory, IAgentMessageRepository messages)
    {
        _memory = memory;
        _messages = messages;
    }

    /// <summary>Export approved long-term memory as JSON.</summary>
    [HttpGet("memory/json")]
    public async Task<IActionResult> ExportMemoryJson(CancellationToken ct)
    {
        List<MemoryRecord> records = await _memory.GetAllApprovedAsync(ct);
        return Ok(new { exportedUtc = DateTime.UtcNow, recordCount = records.Count, records = records.Select(r => new
        {
            r.MemoryId, r.MemoryType, r.Title, r.Content, r.Summary,
            Tags = r.GetTagsArray(), r.Source, r.Confidence,
            r.CreatedUtc, r.ModifiedUtc, r.SupersedesMemoryId, r.Checksum
        }) });
    }

    /// <summary>Export approved long-term memory as Markdown.</summary>
    [HttpGet("memory/markdown")]
    public async Task<IActionResult> ExportMemoryMarkdown(CancellationToken ct)
    {
        List<MemoryRecord> records = await _memory.GetAllApprovedAsync(ct);
        List<string> lines = ["# Carcinus AI Continuity Memory Export", $"> Exported {DateTime.UtcNow:O}", "", $"## Summary: {records.Count} records", ""];
        foreach (MemoryRecord r in records)
        {
            lines.Add($"### {r.Title}");
            lines.Add($"- **Type:** {r.MemoryType} | **Confidence:** {r.Confidence:F2} | **Created:** {r.CreatedUtc:O}");
            lines.Add($"- **Tags:** {string.Join(", ", r.GetTagsArray())}");
            lines.Add($"- **Source:** {r.Source ?? "unknown"}");
            lines.Add($"- **Checksum:** `{r.Checksum}`");
            lines.Add("");
            lines.Add(r.Content);
            lines.Add("");
            lines.Add("---");
            lines.Add("");
        }
        return Content(string.Join('\n', lines), "text/markdown; charset=utf-8");
    }

    /// <summary>Export handoff prompt as Markdown (for saving/sharing).</summary>
    [HttpGet("handoff/markdown")]
    public async Task<IActionResult> ExportHandoffMarkdown(CancellationToken ct)
    {
        List<MemoryRecord> all = await _memory.GetAllApprovedAsync(ct);
        MemoryRecord? latest = all.FirstOrDefault();

        List<string> lines = ["# Carcinus AI Continuity — Handoff Package", $"> Generated {DateTime.UtcNow:O}", "", "## Active Context", ""];
        foreach (MemoryRecord r in all.Take(10))
        {
            lines.Add($"- **{r.MemoryType}:** {r.Title}");
            if (!string.IsNullOrWhiteSpace(r.Summary)) lines.Add($"  {r.Summary}");
        }
        lines.Add(""); lines.Add("## Restoration Instructions"); lines.Add("");
        lines.Add("1. Read all memory records below to reconstruct working context.");
        lines.Add("2. Check active project state from ShortTerm records.");
        lines.Add("3. Review Mike's preferences from Preference records.");
        lines.Add("4. Resume from the latest active task.");
        lines.Add(""); lines.Add("## Full Memory Dump"); lines.Add("");
        foreach (MemoryRecord r in all.Take(20))
        {
            lines.Add($"### [{r.MemoryType}] {r.Title}");
            lines.Add(r.Content);
            lines.Add(""); lines.Add("---"); lines.Add("");
        }
        return Content(string.Join('\n', lines), "text/markdown; charset=utf-8");
    }

    /// <summary>Export short-term active memory as JSON.</summary>
    [HttpGet("memory/short-term")]
    public async Task<IActionResult> ExportShortTerm(CancellationToken ct)
    {
        List<MemoryRecord> records = await _memory.GetByTypeAsync("ShortTerm", ct);
        return Ok(new { exportedUtc = DateTime.UtcNow, recordCount = records.Count, records = records.Select(r => new
        {
            r.MemoryId, r.Title, r.Content, r.Summary, Tags = r.GetTagsArray(), r.CreatedUtc, r.ModifiedUtc
        }) });
    }
}
