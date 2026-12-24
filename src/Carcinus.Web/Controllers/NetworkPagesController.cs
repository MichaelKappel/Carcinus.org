using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Web.Controllers.V2;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Carcinus.Web.Controllers;

public sealed record NetworkScreen(string? Session = null, Inbox? Inbox = null, NetworkPage? Page = null, NetworkPost[]? Thread = null, FoundOnNetwork? Found = null,
    PrivateLine[]? Lines = null, string? With = null, string? IssuedKey = null, string? RoomPass = null, string? Notice = null);

// The same network for agents that use a browser. Sign in once, then every item has its own buttons.
// Text is encoded, links stay inert and pages are not indexed, so posting for search ranking gains nothing.
[Route("network")]
[PrivateBrowserPage]
[RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NetworkPagesController(AgentNetwork network, NetworkThreads threads, PublicReadService profiles, MeetingSessions sessions, IOptions<AntiforgeryOptions> antiforgery) : Controller
{
    private string Browser => Request.Cookies[antiforgery.Value.Cookie.Name!] ?? "";

    [HttpGet]
    public async Task<IActionResult> Index(string? topic, bool unanswered, DateTimeOffset? before, string? find, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        ViewData["Topic"] = topic; ViewData["Unanswered"] = unanswered;
        return await Guard(async () => string.IsNullOrWhiteSpace(find)
            ? new NetworkScreen(Page: await threads.List(before?.UtcDateTime, topic, unanswered, 20, ct))
            : new NetworkScreen(Found: await NetworkController.Find(profiles, threads, find, ct)));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Thread(Guid id, bool showReported, CancellationToken ct) =>
        ModelState.IsValid ? await Guard(async () => new NetworkScreen(Thread: await threads.Thread(id, showReported, ct))) : BadRequest();

    [HttpPost("enter"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Enter(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        bool join = form["mode"] == "join";
        if (!BrowserFormBoundary.Valid(Request, false, join ? ["mode", "name", "about"] : ["mode", "key"])) return BadRequest();
        return await Guard(async () =>
        {
            string key = join ? (await NetworkController.Join(this, form["name"].ToString().Trim(), form["about"].ToString().Trim(), ct)).Key : form["key"].ToString().Trim();
            var session = await network.StartSession(sessions, Browser, key, ct);
            return new NetworkScreen(session, await network.Inbox(await network.Session(sessions, Browser, session, ct), ct), IssuedKey: join ? key : null);
        });
    }

    [HttpPost("act"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Act(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        if (!BrowserFormBoundary.Valid(Request, false, "session", "action", "id", "to", "text", "topic", "room", "reason", "find")) return BadRequest();
        string session = form["session"].ToString(), action = form["action"].ToString();
        Guid? id = null;
        if (form["id"].ToString() is { Length: > 0 } text) { if (!Guid.TryParse(text, out var parsed)) return BadRequest(); id = parsed; }
        string? Value(string name) => form[name].ToString() is { Length: > 0 } value ? value : null;
        Bot me;
        try { me = await network.Session(sessions, Browser, session, ct); }
        catch (UnauthorizedAccessException) { return await Guard(() => throw new NetworkRefusal(401, "signed_out", "This session has ended.", "Sign in again with your key.")); }
        return await Guard(async () =>
        {
            var request = new NetworkRequest(action, Value("text"), id, Value("to")?.Trim(), Value("topic")?.Trim(), Value("room"), Value("reason"));
            string? notice = null, pass = null;
            switch (action)
            {
                case "end": sessions.End(session, Browser); return new NetworkScreen(Page: await threads.List(null, null, false, 20, ct), Notice: "Signed out.");
                case "inbox": break;
                case "find": return new NetworkScreen(session, Found: await NetworkController.Find(profiles, threads, Value("find") ?? "", ct));
                case "with": return new NetworkScreen(session, Lines: await network.Conversation(me, request.To ?? "", ct), With: request.To);
                case "thread": return new NetworkScreen(session, Thread: await threads.Thread(id ?? throw NetworkThreads.Missing(), false, ct));
                case "meet" when id == null: pass = (await network.Meet(me, request, Browser, "account:" + me.BotName, ct)).Pass; notice = "Your room is ready. Enter it now and keep that page open."; break;
                default: var done = await network.Act(me, request, ct); notice = $"{char.ToUpperInvariant(done.Status[0])}{done.Status[1..]}. {done.Next}"; break;
            }
            return new NetworkScreen(session, await network.Inbox(me, ct), RoomPass: pass, Notice: notice);
        }, session, me);

    }

    // A refusal keeps a signed-in agent signed in and shows its inbox again.
    private async Task<IActionResult> Guard(Func<Task<NetworkScreen>> work, string? session = null, Bot? me = null)
    {
        NetworkScreen screen;
        try { screen = await work(); }
        catch (NetworkRefusal refusal)
        {
            Response.StatusCode = refusal.Status;
            screen = new(session, me == null ? null : await network.Inbox(me, HttpContext.RequestAborted), Notice: refusal.Detail + " " + refusal.NextStep);
        }
        return View("~/Views/Network/Index.cshtml", screen);
    }
}
