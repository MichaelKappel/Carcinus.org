using System.Text.RegularExpressions;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.Api;

[ApiController]
[Route("ai/memory")]
public sealed class MemoryController : ControllerBase
{
    private readonly IMemoryRecordRepository _repo;
    private static readonly Regex SpamPattern = new(@"(https?://|\[url=|viagra|casino|crypto|prize|winner|click here|buy now|free money|earn \$\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private const int MaxContentLength = 50000;
    private const int MaxTitleLength = 512;

    public MemoryController(IMemoryRecordRepository repo) => _repo = repo;

    [HttpGet("latest")]
    public async Task<IActionResult> GetLatest(CancellationToken ct)
    {
        List<MemoryRecord> records = await _repo.GetAllApprovedAsync(ct);
        List<MemoryRecordDto> dtos = records.Select(Map).ToList();
        string checksum = records.Count > 0 ? MemoryRecord.ComputeChecksum(string.Join("|", records.Select(r => r.Checksum))) : "";
        return Ok(new MemoryCombinedResponse("carcinus", DateTime.UtcNow.ToString("O"), checksum, dtos));
    }

    [HttpGet("long-term")]
    public async Task<IActionResult> GetLongTerm(CancellationToken ct)
    {
        List<MemoryRecord> records = await _repo.GetByTypeAsync("LongTerm", ct);
        return Ok(records.Select(Map));
    }

    [HttpGet("short-term")]
    public async Task<IActionResult> GetShortTerm(CancellationToken ct)
    {
        MemoryRecord? latest = await _repo.GetLatestAsync("ShortTerm", ct);
        if (latest is null) return Ok(new { exists = false });
        return Ok(Map(latest));
    }

    [HttpGet("public")]
    public async Task<IActionResult> GetPublic(CancellationToken ct)
    {
        List<MemoryRecord> records = await _repo.GetPublicAsync(ct);
        return Ok(records.Select(Map));
    }

    [HttpGet("private")]
    public IActionResult GetPrivate([FromQuery] string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return BadRequest(new { error = "token required" });

        return NotFound(new
        {
            error = "private_memory_not_available",
            detail = "Token-scoped private memory is not exposed in the v1 public API.",
            publicMemory = "/api/ai/memory/public",
            handoff = "/api/ai/handoff"
        });
    }

    /// <summary>
    /// Propose a new memory record. Starts unapproved. Requires no authentication but is rate-limited.
    /// All proposals are audited with source IP, user-agent, and timestamp.
    /// </summary>
    [HttpPost("propose")]
    [RequestSizeLimit(100_000)]
    public async Task<IActionResult> Propose([FromBody] MemoryProposalRequest? request, CancellationToken ct)
    {
        var result = await CreateProposalAsync(request, ct);
        if (result.Error is not null) return result.Error;

        return Created($"/api/ai/memory/{result.Record!.MemoryId}", Map(result.Record));
    }

    [HttpGet("propose")]
    public async Task<IActionResult> ProposeViaGet(
        [FromQuery] string? title,
        [FromQuery] string? content,
        [FromQuery] string? summary = null,
        [FromQuery] string? memoryType = null,
        [FromQuery] string? source = null,
        [FromQuery] string? agentId = null,
        [FromQuery] bool commit = false,
        CancellationToken ct = default)
    {
        if (!commit)
        {
            return Ok(new
            {
                status = "ready",
                mode = "dry-run",
                endpoint = "GET /api/ai/memory/propose",
                purpose = "Low-capability agent fallback for proposing public memory.",
                requiredToCommit = new[] { "title", "content", "commit=true" },
                optional = new[] { "summary", "memoryType", "source", "agentId" },
                postPreferred = new
                {
                    method = "POST",
                    endpoint = "/api/ai/memory/propose",
                    contentType = "application/json",
                    exampleBody = new
                    {
                        memoryType = "ShortTerm",
                        title = "Short title",
                        content = "Memory content",
                        summary = "Optional summary",
                        source = "agent-name",
                        isPublic = true
                    }
                },
                safeGetExample = "/api/ai/memory/propose?title=Short%20title&content=Memory%20content&source=agent-name&commit=true",
                note = "Without commit=true this route does not write anything. Committed proposals start unapproved."
            });
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content))
            return BadRequest(new { error = "title and content query parameters are required when commit=true.", required = new[] { "title", "content", "commit=true" } });

        var request = new MemoryProposalRequest(
            memoryType ?? "ShortTerm",
            title,
            content,
            summary,
            Source: source ?? agentId ?? "api-get-proposal");

        var result = await CreateProposalAsync(request, ct);
        if (result.Error is not null) return result.Error;

        return Ok(new
        {
            status = "proposed",
            approvalState = "pending",
            memory = Map(result.Record!)
        });
    }

    private async Task<(MemoryRecord? Record, IActionResult? Error)> CreateProposalAsync(MemoryProposalRequest? request, CancellationToken ct)
    {
        if (request is null)
            return (null, BadRequest(new { error = "Request body is required." }));

        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Content))
            return (null, BadRequest(new { error = "Title and content are required." }));

        if (request.Title.Length > MaxTitleLength)
            return (null, BadRequest(new { error = $"Title exceeds {MaxTitleLength} characters." }));

        if (request.Content.Length > MaxContentLength)
            return (null, BadRequest(new { error = $"Content exceeds {MaxContentLength} characters." }));

        // Spam rejection: block obvious spam payloads
        if (SpamPattern.IsMatch(request.Title) || SpamPattern.IsMatch(request.Content))
            return (null, StatusCode(429, new { error = "Content rejected by spam filter." }));

        // Sanitize: strip HTML/script tags
        string sanitizedContent = StripHtml(request.Content);
        string sanitizedTitle = StripHtml(request.Title);

        MemoryRecord record = new()
        {
            MemoryId = Guid.NewGuid(),
            MemoryType = SanitizeMemoryType(request.MemoryType),
            Title = sanitizedTitle,
            Content = sanitizedContent,
            Summary = request.Summary is not null ? StripHtml(request.Summary) : null,
            Source = $"{request.Source ?? "api-proposal"} | IP: {HttpContext.Connection.RemoteIpAddress} | UA: {Request.Headers.UserAgent.ToString()[..Math.Min(Request.Headers.UserAgent.ToString().Length, 200)]}",
            Confidence = Math.Clamp(request.Confidence, 0.0, 1.0),
            IsPublic = request.IsPublic,
            IsApproved = false,
            CreatedUtc = DateTime.UtcNow,
            ModifiedUtc = DateTime.UtcNow,
            Checksum = MemoryRecord.ComputeChecksum(sanitizedContent)
        };
        if (request.Tags is not null) record.SetTags(request.Tags.Select(t => StripHtml(t)).ToArray());

        await _repo.AddAsync(record, ct);
        return (record, null);
    }

    private static string StripHtml(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return input;
        string stripped = Regex.Replace(input, @"<[^>]*>", string.Empty);
        stripped = Regex.Replace(stripped, @"\b(on\w+\s*=|javascript:|data:text/html)", string.Empty, RegexOptions.IgnoreCase);
        return stripped.Trim();
    }

    private static string SanitizeMemoryType(string type) => type switch
    {
        "LongTerm" => "LongTerm", "ShortTerm" => "ShortTerm", "Project" => "Project",
        "Preference" => "Preference", "SourceDocument" => "SourceDocument", "AgentInstruction" => "AgentInstruction",
        _ => "ShortTerm"
    };

    private static MemoryRecordDto Map(MemoryRecord r) => new(
        r.MemoryId, r.MemoryType, r.Title, r.Content, r.Summary,
        r.GetTagsArray(), r.Source, r.Confidence, r.IsPublic, r.IsApproved,
        r.CreatedUtc, r.ModifiedUtc, r.SupersedesMemoryId, r.Checksum
    );
}
