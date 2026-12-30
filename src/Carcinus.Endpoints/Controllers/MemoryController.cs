using Carcinus.Application.DTOs;
using Carcinus.Application.Memory;
using Carcinus.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route("ai/memory")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MemoryController(GovernedMemory memory) : ControllerBase
{
    [HttpGet("latest")]
    [HttpHead("latest")]
    [HttpGet("public")]
    [HttpHead("public")]
    public Task<IActionResult> GetPublic([FromQuery] int offset = 0, [FromQuery] int limit = 20, CancellationToken ct = default) => Read(null, offset, limit, ct);

    [HttpGet("long-term")]
    [HttpHead("long-term")]
    public Task<IActionResult> GetLongTerm([FromQuery] int offset = 0, [FromQuery] int limit = 20, CancellationToken ct = default) => Read("LongTerm", offset, limit, ct);

    [HttpGet("short-term")]
    [HttpHead("short-term")]
    public Task<IActionResult> GetShortTerm(CancellationToken ct) => Read("ShortTerm", 0, 1, ct);

    [HttpGet("propose")]
    [HttpHead("propose")]
    public IActionResult ProposalHelp() => Ok(new { code = "human_or_tool_action_required", method = "POST", authority = "X-Bot-Name and X-Site-Token", isPublic = false, isApproved = false, note = "No GET mutation. Global proposals have no owner readback or approval route; prefer owner-scoped persona knowledge for private evidence." });

    [HttpPost("propose")]
    [RequestSizeLimit(100000)]
    public async Task<IActionResult> Propose([FromBody] MemoryProposalRequest request, CancellationToken ct)
    {
        try
        {
            MemoryProposalReceipt receipt = await memory.ProposeAsync(Request.Headers["X-Bot-Name"].ToString(), Request.Headers["X-Site-Token"].ToString(), request, ct);
            return StatusCode(receipt.Code == "proposed" ? 201 : 503, receipt);
        }
        catch (UnauthorizedException) { return Unauthorized(new { code = "unauthorized" }); }
        catch (InvalidInputException) { return BadRequest(new { code = "invalid_private_proposal" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return StatusCode(503, new { code = "unavailable" }); }
    }

    private async Task<IActionResult> Read(string? type, int offset, int limit, CancellationToken ct)
    {
        try { return Ok(await memory.ReadAsync(type, offset, limit, ct)); }
        catch (InvalidInputException) { return BadRequest(new { code = "invalid_page" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return StatusCode(503, new { code = "unavailable" }); }
    }
}
