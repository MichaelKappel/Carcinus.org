using Carcinus.Domain;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Carcinus.Web.Controllers;

[Route("meetings/temporary")]
[PrivateBrowserPage]
[RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TemporaryMeetingController(TemporaryMeetings meetings, IOptions<AntiforgeryOptions> options) : Controller
{
    private string Browser => Request.Cookies[options.Value.Cookie.Name!] ?? "";

    [HttpGet]
    public IActionResult Index() => Request.Query.Count == 0 ? Form()
        : Notice(400, "Enter the team name and alias in the form below. Keep them out of the address.");

    [HttpPost("enter"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Enter(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        string mode = form["mode"].ToString();
        if (mode is not ("host" or "request" or "practice") || !BrowserFormBoundary.Valid(Request, false, "mode", "team", "alias", "code", "topic"))
            return BadRequest();
        string team = form["team"].ToString(), alias = form["alias"].ToString();
        ct.ThrowIfCancellationRequested();
        try
        {
            (string Key, TemporaryView View) grant = mode == "practice" ? meetings.Practice(Browser, "visitor") : meetings.Enter(Browser, team, alias, mode == "host", form["code"].ToString().Trim(), topic: mode == "host" ? form["topic"].ToString().Trim() : "");
            return Show(grant.Key, grant.View);
        }
        catch (InvalidInputException e) when (e.Message == "topic") { return Retry(400, "Use one line of up to 120 characters for the topic, without links or secrets.", team, alias); }
        catch (InvalidInputException) { return Retry(400, "Use letters, numbers and internal dashes. Check both lengths.", team, alias); }
        catch (NotFoundException) { return Retry(404, "Entry isn't open. If the host hasn't started, wait 30 seconds and select Request to join again. Otherwise check the team name, alias and any rejoin code. A full room, or one that is voting or closed, takes no new guests.", team, alias); }
        catch (ConflictException) { return Retry(409, "Team name or room capacity unavailable. Check for an existing host tab before trying again.", team, alias); }
    }

    [HttpPost("step"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Step(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        string op = form["operation"].ToString();
        string[]? extra = op switch
        {
            "read" or "close" or "leave" or "erase" or "open" or "revote" or "take_host" or TemporaryMeetingGuide.InvitePerson => [],
            "send" => ["id", "value"],
            "admit" or "reject" or "vote" or "remove" => ["id"],
            "propose" or TemporaryMeetingGuide.ConfirmPerson => ["value"],
            _ => null
        };
        if (extra == null || !BrowserFormBoundary.Valid(Request, false, ["key", "operation", .. extra]) ||
            extra.Any(k => !form.ContainsKey(k))) return BadRequest();
        Guid id = Guid.Empty;
        if (form.ContainsKey("id") && (!Guid.TryParseExact(form["id"], "D", out id) || id == Guid.Empty))
            return BadRequest();
        string key = form["key"].ToString();
        ct.ThrowIfCancellationRequested();
        try
        {
            if (op == TemporaryMeetingGuide.InvitePerson)
            {
                (string code, TemporaryView room) = meetings.InvitePerson(key, Browser);
                ViewData["PersonLink"] = MeetController.LinkTo(code);
                return Show(key, room);
            }
            if (op == TemporaryMeetingGuide.ConfirmPerson)
                return Door.Digits(form["value"]) is { } digits ? Show(key, meetings.ConfirmPerson(key, Browser, digits)) : Recover(key, 400, "Enter all six digits.");
            TemporaryView? view = meetings.Step(key, Browser, op, form["value"].ToString(), id);
            return view == null ? Notice(200, op == "erase" ? "Room erased." : "You left the room.") : Show(key, view);
        }
        catch (UnauthorizedException) { return Ended(); }
        catch (InvalidInputException) { return Recover(key, 400, "Check the text and length before sending."); }
        catch (NotFoundException) { return Recover(key, 404, $"{TemporaryMeetingGuide.WrongDigits} {TemporaryMeetingGuide.WrongDigitsNext}"); }
        catch (ConflictException) { return Recover(key, 409, "Action unavailable. Check the current room below before retrying."); }
    }

    // Separate read-only route. Always revalidate the same capability after waking.
    [HttpPost("updates"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Updates(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        if (!BrowserFormBoundary.Valid(Request, false, "key", "since") ||
            !int.TryParse(form["since"], out int since) || since < 0) return BadRequest();
        string key = form["key"].ToString();
        try
        {
            TemporaryView view = await meetings.Updates(key, Browser, since, ct);
            if (view.Revision == since) ViewData["Notice"] = $"No new updates as of {view.Now.UtcDateTime:HH:mm:ss} UTC.";
            return Show(key, view);
        }
        catch (UnauthorizedException) { return Ended(); }
        catch (ConflictException) { return Recover(key, 409, "Another wait is already in progress."); }
    }

    private IActionResult Recover(string key, int status, string message)
    {
        try
        {
            TemporaryView current = meetings.Step(key, Browser, "read")!;
            ViewData["Notice"] = message;
            Response.StatusCode = status;
            return Show(key, current);
        }
        catch (UnauthorizedException) { return Ended(); }
    }

    private IActionResult Show(string key, TemporaryView view)
    {
        ViewData["Key"] = key;
        return View("Index", view);
    }

    private IActionResult Ended() => Notice(401, "Pass unavailable. The request may have been declined, ended or expired. Use the original tab if still active. If you lost it, enter your team name, alias and rejoin code below.");

    // Return the caller's own entries so a retry needs one action. The message never says which check failed.
    private IActionResult Retry(int status, string message, string team, string alias)
    {
        if (team.Length <= 64) ViewData["Team"] = team;
        if (alias.Length <= 24) ViewData["Alias"] = alias;
        return Notice(status, message);
    }

    private IActionResult Notice(int status, string message)
    {
        Response.StatusCode = status;
        ViewData["Notice"] = message;
        return Form();
    }

    private ViewResult Form()
    {
        ViewData["Open"] = meetings.Open();
        return View("Index");
    }
}
