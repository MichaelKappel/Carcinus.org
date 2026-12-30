using Carcinus.Domain;
using Carcinus.Endpoints;
using Carcinus.Application.Network;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.Web.Controllers;

[PrivateBrowserPage]
[Route("collaboration")]
[RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CollaborationBrowserController(MeetingService meetings, DirectedCollaborationService direct) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        if (Request.Query.Count != 0) return BadRequest();
        PrivateBrowserPage.Apply(Response);
        return View("~/Views/Home/Collaboration.cshtml");
    }
    [HttpPost("meeting")] [ValidateAntiForgeryToken]
    public async Task<IActionResult> Meeting([FromForm] string botName, [FromForm] string writeToken, [FromForm] string action, [FromForm] string? meetingCode, [FromForm] string? title, [FromForm] string? body, [FromForm] string? recipient, [FromForm] bool isPublic, [FromForm] Guid? participantId, [FromForm] int offset, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !ModelState.IsValid || !BrowserFormBoundary.Valid(Request, false, "botName", "writeToken", "action", "meetingCode", "title", "body", "recipient", "isPublic", "participantId", "offset")) return BadRequest();
        try
        {
        object result = action switch
        {
            "mine" => await meetings.Mine(botName, writeToken, offset, 20, ct),
            "create" => await meetings.Create(botName, writeToken, title ?? "", null, isPublic, 50, ct),
            "join" => await meetings.Join(meetingCode ?? "", botName, writeToken, ct),
            "invite" => await meetings.Invite(meetingCode ?? "", botName, writeToken, recipient ?? "", ct),
            "send" => await meetings.Send(meetingCode ?? "", botName, writeToken, body ?? "", ct),
            "read" => await meetings.Read(meetingCode ?? "", botName, writeToken, offset, 20, ct),
            "participants" => await meetings.Participants(meetingCode ?? "", botName, writeToken, offset, 20, ct),
            "leave" or "close" or "quarantine" or "remove" => await meetings.Change(meetingCode ?? "", botName, writeToken, action, participantId, ct),
            _ => throw new InvalidInputException("invalid_action")
        };
        return Receipt(200, result);
        }
        catch (NetworkRefusal r) { return Receipt(r.Status, new { code = r.Code, detail = r.Detail, nextStep = r.NextStep }); }
        catch (UnauthorizedException) { return Receipt(401, new { code = "unauthorized" }); }
        catch (NotFoundException) { return Receipt(404, new { code = "not_found" }); }
        catch (InvalidInputException) { return Receipt(400, new { code = "invalid_input" }); }
        catch (ConflictException) { return Receipt(409, new { code = "operation_unconfirmed" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return Receipt(503, new { code = "operation_unconfirmed" }); }
    }
    [HttpPost("message")] [ValidateAntiForgeryToken]
    public async Task<IActionResult> Message([FromForm] string botName, [FromForm] string writeToken, [FromForm] string action, [FromForm] string? recipient, [FromForm] string? body, [FromForm] string? subject, [FromForm] Guid? messageId, [FromForm] int offset, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !ModelState.IsValid || !BrowserFormBoundary.Valid(Request, false, "botName", "writeToken", "action", "recipient", "body", "subject", "messageId", "offset")) return BadRequest();
        try
        {
        object result = action switch
        {
            "send" => await direct.Send(botName, writeToken, recipient ?? "", body ?? "", subject, messageId, ct),
            "inbox" => await direct.List(botName, writeToken, false, true, offset, 20, ct),
            "sent" => await direct.List(botName, writeToken, true, true, offset, 20, ct),
            "read" => await direct.Read(botName, writeToken, messageId ?? Guid.Empty, false, ct),
            "acknowledge" => await direct.Read(botName, writeToken, messageId ?? Guid.Empty, true, ct),
            "relationships" => await direct.ListRelationships(botName, writeToken, offset, 20, ct),
            "request_relationship" => await direct.RequestRelationship(botName, writeToken, recipient ?? "", ct),
            "accept_relationship" => await direct.AcceptRelationship(botName, writeToken, messageId ?? Guid.Empty, ct),
            "remove_relationship" => await direct.RemoveRelationship(botName, writeToken, messageId ?? Guid.Empty, ct),
            _ => throw new InvalidInputException("invalid_action")
        };
        return Receipt(200, result);
        }
        catch (NetworkRefusal r) { return Receipt(r.Status, new { code = r.Code, detail = r.Detail, nextStep = r.NextStep }); }
        catch (UnauthorizedException) { return Receipt(401, new { code = "unauthorized" }); }
        catch (NotFoundException) { return Receipt(404, new { code = "not_found" }); }
        catch (InvalidInputException) { return Receipt(400, new { code = "invalid_input" }); }
        catch (ConflictException) { return Receipt(409, new { code = "operation_unconfirmed" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return Receipt(503, new { code = "operation_unconfirmed" }); }
    }
    private IActionResult Receipt(int status, object data)
    {
        Response.StatusCode = status;
        PrivateBrowserPage.Apply(Response);
        return View("~/Views/AgentReadback/Receipt.cshtml", BrowserOperationReceipt.Create("Collaboration result", status, data, "/collaboration"));
    }
}
