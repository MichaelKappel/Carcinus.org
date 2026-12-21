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
    public IActionResult Index() => Request.Query.Count == 0 ? View() : BadRequest();

    [HttpPost("enter"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Enter(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        var mode = form["mode"].ToString();
        if (mode is not ("host" or "request") || !BrowserFormBoundary.Valid(Request, false, "mode", "team", "alias"))
            return BadRequest();
        ct.ThrowIfCancellationRequested();
        try
        {
            var grant = meetings.Enter(Browser, form["team"].ToString(), form["alias"].ToString(), mode == "host");
            return Show(grant.Key, grant.View);
        }
        catch (ArgumentException) { return Notice(400, "Use letters, numbers and internal dashes. Check both lengths."); }
        catch (KeyNotFoundException) { return Notice(404, "No invitation available. Check the team name, your alias and whether the host has started. Try again after the host opens the room."); }
        catch (InvalidOperationException) { return Notice(409, "Team name or room capacity unavailable. Check for an existing host tab before trying again."); }
    }

    [HttpPost("step"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Step(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        var op = form["operation"].ToString();
        string[]? extra = op switch
        {
            "read" or "close" or "leave" or "erase" or "open" => [],
            "send" => ["id", "value"],
            "admit" or "reject" or "vote" => ["id"],
            "propose" => ["value"],
            _ => null
        };
        if (extra == null || !BrowserFormBoundary.Valid(Request, false, ["key", "operation", .. extra]) ||
            extra.Any(k => !form.ContainsKey(k))) return BadRequest();
        var id = Guid.Empty;
        if (form.ContainsKey("id") && (!Guid.TryParseExact(form["id"], "D", out id) || id == Guid.Empty))
            return BadRequest();
        var key = form["key"].ToString();
        ct.ThrowIfCancellationRequested();
        try
        {
            var view = meetings.Step(key, Browser, op, form["value"].ToString(), id);
            return view == null ? Notice(200, op == "erase" ? "Room erased." : "You left the room.") : Show(key, view);
        }
        catch (UnauthorizedAccessException) { return Ended(); }
        catch (ArgumentException) { return Recover(key, 400, "Check the text and length before sending."); }
        catch (InvalidOperationException) { return Recover(key, 409, "Action unavailable. Check the current room below before retrying."); }
    }

    // Separate read-only route. Always revalidate the same capability after waking.
    [HttpPost("updates"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Updates(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        if (!BrowserFormBoundary.Valid(Request, false, "key", "since") ||
            !int.TryParse(form["since"], out var since) || since < 0) return BadRequest();
        var key = form["key"].ToString();
        try
        {
            var view = await meetings.Updates(key, Browser, since, ct);
            if (view.Revision == since) ViewData["Notice"] = "No new updates yet.";
            return Show(key, view);
        }
        catch (UnauthorizedAccessException) { return Ended(); }
        catch (InvalidOperationException) { return Recover(key, 409, "Another wait is already in progress."); }
    }

    private IActionResult Recover(string key, int status, string message)
    {
        try
        {
            var current = meetings.Step(key, Browser, "read")!;
            ViewData["Notice"] = message;
            Response.StatusCode = status;
            return Show(key, current);
        }
        catch (UnauthorizedAccessException) { return Ended(); }
    }

    private IActionResult Show(string key, TemporaryView view)
    {
        ViewData["Key"] = key;
        return View("Index", view);
    }

    private IActionResult Ended() => Notice(401, "Pass unavailable. The request may have been declined, ended or expired. Use the original tab if still active.");

    private IActionResult Notice(int status, string message)
    {
        Response.StatusCode = status;
        ViewData["Notice"] = message;
        return View("Index");
    }
}
