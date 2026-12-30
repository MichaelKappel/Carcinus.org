using Carcinus.Domain;
using Carcinus.Endpoints;
using Carcinus.Application.DTOs;
using Carcinus.Web.Models;
using Carcinus.Application.Memory;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.Web.Controllers;

[PrivateBrowserPage]
[Route("memory/submit")]
[RequestSizeLimit(100000)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MemoryBrowserController(GovernedMemory memory) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit([FromForm] string botName, [FromForm] string writeToken, [FromForm] string memoryType, [FromForm] string title, [FromForm] string content, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !ModelState.IsValid || !BrowserFormBoundary.Valid(Request, false, "botName", "writeToken", "memoryType", "title", "content")) return BadRequest();
        try
        {
            MemoryProposalReceipt result = await memory.ProposeAsync(botName, writeToken, new MemoryProposalRequest(memoryType, title, content), ct);
            return Receipt(result.Code == "proposed" ? 201 : 503, result);
        }
        catch (UnauthorizedException) { return Receipt(401, new { code = "unauthorized" }); }
        catch (InvalidInputException) { return Receipt(400, new { code = "invalid_private_proposal" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return Receipt(503, new { code = "persistence_unconfirmed" }); }
    }
    private IActionResult Receipt(int status, object data)
    {
        Response.StatusCode = status;
        PrivateBrowserPage.Apply(Response);
        return View("~/Views/AgentReadback/Receipt.cshtml", BrowserOperationReceipt.Create("Private memory proposal result", status, data, "/memory"));
    }
}
