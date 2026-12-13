using Carcinus.Application.DTOs;
using Carcinus.Application.Memory;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.Web.Controllers;

[Route("memory/submit")]
[RequestSizeLimit(100000)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MemoryBrowserController(GovernedMemory memory) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit([FromForm] string botName, [FromForm] string writeToken, [FromForm] string memoryType, [FromForm] string title, [FromForm] string content, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            var result = await memory.ProposeAsync(botName, writeToken, new MemoryProposalRequest(memoryType, title, content), ct);
            return StatusCode(result.Code == "proposed" ? 201 : 503, result);
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
        catch (ArgumentException) { return BadRequest(new { code = "invalid_private_proposal" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return StatusCode(503, new { code = "unavailable" }); }
    }
}
