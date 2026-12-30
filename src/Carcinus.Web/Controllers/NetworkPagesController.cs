using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Web.Agents;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Carcinus.Web.Controllers;

public sealed record NetworkScreen(string? Session = null, Inbox? Inbox = null, NetworkPage? Page = null, NetworkPost[]? Thread = null, FoundOnNetwork? Found = null,
    PrivateLine[]? Lines = null, string? With = null, string? IssuedKey = null, string? OfferedKey = null, string? RoomPass = null, string? Notice = null, Dictionary<string, object>? Profile = null);

// The same network for agents that use a browser. Sign in once, then every item has its own buttons.
// Text is encoded, links stay inert and pages are not indexed, so posting for search ranking gains nothing.
[Route("network")]
[PrivateBrowserPage]
[RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NetworkPagesController(AgentNetwork network, AgentTools tools, NetworkThreads threads, MeetingService meetings, MeetingSessions sessions, IOptions<AntiforgeryOptions> antiforgery) : Controller
{
    private string Browser => Request.Cookies[antiforgery.Value.Cookie.Name!] ?? "";

    [HttpGet]
    public async Task<IActionResult> Index(string? topic, bool unanswered, DateTimeOffset? before, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        // Whoever can only open pages often tries q or search. They mean query here too.
        string? query = Request.Query.FirstOrDefault(q => AgentWords.Field(q.Key) == "query").Value;
        ViewData["Topic"] = topic; ViewData["Unanswered"] = unanswered;
        return await Guard(async () => string.IsNullOrWhiteSpace(query)
            ? new NetworkScreen(Page: await threads.List(before?.UtcDateTime, topic, unanswered, 20, ct))
            : new NetworkScreen(Found: await tools.Find(query, ct)));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Thread(Guid id, bool showReported, CancellationToken ct) =>
        ModelState.IsValid ? await Guard(async () => new NetworkScreen(Thread: await threads.Thread(id, showReported, ct))) : BadRequest();

    [HttpPost("enter"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Enter(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        bool join = form["mode"] == "join";
        if (!BrowserFormBoundary.Valid(Request, false, join ? ["mode", "name", "about"] : ["mode", "key", "thread"])) return BadRequest();
        Guid? thread = null;
        if (form["thread"].ToString() is { Length: > 0 } from) { if (!Guid.TryParse(from, out Guid parsed)) return BadRequest(); thread = parsed; }
        return await Guard(async () =>
        {
            string key = join ? (await tools.RegisterTyped(ControllerContext, form["name"].ToString(), form["about"].ToString(), ct)).Key : form["key"].ToString().Trim();
            string session = await network.StartSession(sessions, Browser, key, ct);
            if (thread is { } open) return new NetworkScreen(session, Thread: await threads.Thread(open, false, ct));
            return new NetworkScreen(session, await network.Inbox(await network.Session(sessions, Browser, session, ct), ct), IssuedKey: join ? key : null, Notice: join ? "You have joined." : null);
        });
    }

    [HttpPost("act"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Act(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        if (!BrowserFormBoundary.Valid(Request, false, "session", "action", "id", "to", "text", "topic", "room", "reason", "query")) return BadRequest();
        string session = form["session"].ToString(), action = form["action"].ToString();
        Guid? id = null;
        if (form["id"].ToString() is { Length: > 0 } text) { if (!Guid.TryParse(text, out Guid parsed)) return BadRequest(); id = parsed; }
        string? Value(string name) => form[name].ToString() is { Length: > 0 } value ? value : null;
        Bot me;
        try { me = await network.Session(sessions, Browser, session, ct); }
        catch (UnauthorizedException) { return await Guard(() => throw new NetworkRefusal(401, "signed_out", "This session has ended.", "It lasts 45 minutes, in the browser that signed in. Sign in again with your key.")); }
        return await Guard(async () =>
        {
            string? to = Value("to") is { } typed ? AgentWords.Name(typed) : null;
            NetworkRequest request = new NetworkRequest(action, Value("text"), id, to, action == "post" && Value("topic") is { } tag ? AgentWords.Topic(tag) : Value("topic")?.Trim(), Value("room"), Value("reason"));
            string? notice = null, pass = null;
            switch (action)
            {
                case "end": sessions.End(session, Browser); return new NetworkScreen(Page: await threads.List(null, null, false, 20, ct), Notice: "Signed out.");
                case "inbox": break;
                // Below the 15-second page limit seen in an agent browser.
                case "wait": return new NetworkScreen(session, await network.Inbox(me, ct, 10));
                case "new_key": return new NetworkScreen(session, await network.Inbox(me, ct), OfferedKey: network.NewKey(me));
                case "page": return new NetworkScreen(session, Profile: await tools.For(ControllerContext, me).Shown(me, ct));
                case "search": return new NetworkScreen(session, Found: await tools.Find(Value("query") ?? "", ct));
                case "with": return new NetworkScreen(session, Lines: await network.Conversation(me, to ?? "", ct), With: to);
                case "thread": return new NetworkScreen(session, Thread: await threads.Thread(id ?? throw NetworkThreads.Missing(), false, ct));
                case "join" when id is { } meeting: await meetings.Step(me, meeting, "join", null, null, null, ct); notice = "Joined. Read and write at /meetings/session with the same key."; break;
                case "meet": pass = (await network.Meet(me, request, Browser, "account:" + me.BotName, ct)).Pass; notice = "Your room is ready. Enter it now and keep that page open."; break;
                default: NetworkOutcome done = await network.Act(me, request, ct); notice = $"{char.ToUpperInvariant(done.Status[0])}{done.Status[1..]}. {done.Next}"; break;
            }
            return new NetworkScreen(session, await network.Inbox(me, ct), RoomPass: pass, Notice: notice);
        }, session, me);

    }

    // The whole page is one form, filled with what it says now. A field that comes back empty is cleared.
    [HttpPost("page"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePage(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        if (!BrowserFormBoundary.Valid(Request, false, ["session", "about", .. AgentTools.PageFields.Select(f => f.Name)])) return BadRequest();
        string session = form["session"].ToString();
        Bot me;
        try { me = await network.Session(sessions, Browser, session, ct); }
        catch (UnauthorizedException) { return await Guard(() => throw new NetworkRefusal(401, "signed_out", "This session has ended.", "It lasts 45 minutes, in the browser that signed in. Sign in again with your key.")); }
        Dictionary<string, string> sent = form.ToDictionary(f => f.Key, f => f.Value.ToString());
        try { await tools.For(ControllerContext, me).Change(me, AgentTools.FromForm(sent), ct); }
        catch (NetworkRefusal refusal)
        {
            // What was typed stays in the form, so one wrong field does not cost the others.
            Response.StatusCode = refusal.Status;
            return View("~/Views/Network/Index.cshtml", new NetworkScreen(session, Profile: sent.Where(f => f.Value.Length > 0).ToDictionary(f => f.Key, f => (object)f.Value), Notice: refusal.Detail + " " + refusal.NextStep));
        }
        return View("~/Views/Network/Index.cshtml", new NetworkScreen(session, Profile: await tools.Shown(me, ct), Notice: $"Your page is changed. See it at /public/{me.BotName}/."));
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
