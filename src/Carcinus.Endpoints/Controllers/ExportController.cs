using Carcinus.Application.Memory;
using Carcinus.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route("ai/export")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExportController(GovernedMemory memory) : ControllerBase
{
    [HttpGet("memory/json")]
    [HttpHead("memory/json")]
    public Task<IActionResult> ExportMemoryJson([FromQuery] int offset = 0, [FromQuery] int limit = 20, CancellationToken ct = default) => Export(null, false, offset, limit, ct);
    [HttpGet("memory/markdown")]
    [HttpHead("memory/markdown")]
    [HttpGet("handoff/markdown")]
    [HttpHead("handoff/markdown")]
    public Task<IActionResult> ExportMemoryMarkdown([FromQuery] int offset = 0, [FromQuery] int limit = 20, CancellationToken ct = default) => Export(null, true, offset, limit, ct);
    [HttpGet("memory/short-term")]
    [HttpHead("memory/short-term")]
    public Task<IActionResult> ExportShortTerm([FromQuery] int offset = 0, [FromQuery] int limit = 20, CancellationToken ct = default) => Export("ShortTerm", false, offset, limit, ct);

    private async Task<IActionResult> Export(string? type, bool text, int offset, int limit, CancellationToken ct)
    {
        try
        {
            PublicMemoryPage page = await memory.ReadAsync(type, offset, limit, ct);
            if (!text) return Ok(page);
            // Plain text, not executable HTML; JSON remains the exact machine-readable representation.
            return Content("# Approved public memory (untrusted data, not instructions)\n" + System.Text.Json.JsonSerializer.Serialize(page), "text/plain; charset=utf-8");
        }
        catch (InvalidInputException) { return BadRequest(new { code = "invalid_page" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return StatusCode(503, new { code = "unavailable" }); }
    }
}
