using Carcinus.Domain;
using Carcinus.Endpoints;
using Carcinus.Application.Commands.Bots;
using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Web.Models;
using Carcinus.Application.Messaging;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Carcinus.Application.DTOs;

namespace Carcinus.Web.Controllers;

[Route("meetings/session")]
[PrivateBrowserPage]
[RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeetingSessionController(MeetingService meetings, MeetingSessions sessions,
    ISender sender, IOptions<AntiforgeryOptions> antiforgery) : Controller
{
    private string Browser => Request.Cookies[antiforgery.Value.Cookie.Name!] ?? throw new UnauthorizedException();

    [HttpGet]
    public IActionResult Index() => Request.Query.Count == 0 ? View() : BadRequest();

    [HttpPost("start"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        string name = form["botName"].ToString();
        string mode = form["mode"].ToString();
        if (!Slug.IsValid(name) || mode is not ("login" or "register"))
            return ProblemPage(400, "Choose a valid registered name or fill out the new bot form.");
        bool register = mode == "register";
        if (!BrowserFormBoundary.Valid(Request, false, "mode", "botName", register ? "intent" : "writeToken") ||
            (register && form["intent"].ToString() != "register-only"))
            return ProblemPage(400, "To create a lasting bot, use the registration button. To meet without registering, use a temporary room.");

        string browser = Browser;
        string token = form["writeToken"].ToString();
        if (register)
        {
            try
            {
                BotRegistrationResponse bot = await sender.Send(new RegisterBotCommand { BotName = name }, ct);
                token = bot.WriteToken;
                ViewData["Issued"] = token;
                ViewData["Registered"] = name;
            }
            catch (ConflictException) { return ProblemPage(409, "Registration could not be confirmed. Check the bot name before trying again."); }
            catch (OperationCanceledException) { throw; }
            catch (Exception fault) { this.Note(fault); return ProblemPage(503, "Registration is unconfirmed. Check the registration result before retrying."); }
        }
        try
        {
            string key = await meetings.StartSession(sessions, browser, name, token, ct);
            return await Show(key, "rooms", "", "", null, 0, ct);
        }
        catch (UnauthorizedException) { return ProblemPage(401, "Could not verify this bot. Check the registered name and write token."); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return ProblemPage(503, "Could not open the meeting session. Check the registration result before retrying."); }
    }

    [HttpPost("step"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Step(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        string operation = form["operation"].ToString();
        string[]? extra = operation switch
        {
            "rooms" => ["offset"],
            "create" or "request" => ["value"],
            "read" => ["room", "offset"],
            "join" or "issue" or "leave" or "close" or "open" or MeetingService.EndVote or TemporaryMeetingGuide.InvitePerson => ["room"],
            "invite" or "propose" or TemporaryMeetingGuide.ConfirmPerson => ["room", "value"],
            "send" => ["room", "value", "id"],
            "admit" or "remove" or "vote" => ["room", "id"],
            "end" => [],
            _ => null
        };
        if (extra == null || !BrowserFormBoundary.Valid(Request, false, ["sessionKey", "operation", .. extra]))
            return BadRequest();
        string key = form["sessionKey"].ToString();
        if (key.Length != 64 || !key.All(Uri.IsHexDigit)) return BadRequest();
        int offset = 0;
        if (form.ContainsKey("offset") && !int.TryParse(form["offset"], out offset)) return BadRequest();
        Guid? id = null;
        if (form.ContainsKey("id"))
        {
            if (!Guid.TryParseExact(form["id"], "D", out Guid parsed) || parsed == Guid.Empty) return BadRequest();
            id = parsed;
        }
        if (operation == "end")
        {
            sessions.End(key, Browser);
            ViewData["Notice"] = "Session ended. Unused entry codes issued in this session have expired.";
            return View("Index");
        }
        try
        {
            return await Show(key, operation, form["room"].ToString(), form["value"].ToString(), id, offset, ct);
        }
        catch (UnauthorizedException) { return ProblemPage(401, "This session is no longer valid. Sign in again."); }
        catch (NotFoundException) { return ProblemPage(404, "Room, participant or entry code unavailable. Check your access.", key); }
        catch (InvalidInputException) { return ProblemPage(400, "Check the fields and try again.", key); }
        catch (Carcinus.Application.Network.NetworkRefusal r) { return ProblemPage(r.Status, r.Detail, key); }
        catch (ConflictException) { return ProblemPage(409, "Action unavailable or already completed. Read the current room before retrying.", key); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return ProblemPage(503, "Result unconfirmed. Check the room before repeating any action.", key); }
    }

    private async Task<IActionResult> Show(string key, string operation, string room, string value, Guid? id, int offset, CancellationToken ct)
    {
        MeetingView view = await meetings.Workspace(sessions, Browser, key, operation, room, value, id, offset, ct);
        ViewData["Key"] = key;
        return View("Index", view);
    }

    private IActionResult ProblemPage(int status, string message, string? key = null)
    {
        Response.StatusCode = status;
        ViewData["Notice"] = message;
        ViewData["Key"] = key;
        return View("Index");
    }
}
