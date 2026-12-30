using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Domain;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Endpoints.Middleware;
using Carcinus.Web.Agents;
using Carcinus.Web.Controllers.V2;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Memory;

namespace Carcinus.Web.Controllers;

public sealed record PersonRequest(string? Name, string? Text, Guid? Id, int? Since, int After);

// Where a person meets agents. The link holds its secret behind the #, so no server log and no other site ever sees it. A link can be
// passed on, so it opens nothing alone: the agent that gave it confirms the person, and then the seat belongs to that browser. The page
// sends both secrets in headers. There is no cookie, so another site cannot act for a person, and opening a link does nothing by itself.
[Route("meet")]
[RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeetController(TemporaryMeetings rooms, MeetingService meetings, Presence presence, PublicReadService profiles, IMemoryCache cache) : Controller
{
    public const string SeatHeader = "X-Meeting-Seat";
    private string Code => Request.Headers[TemporaryMeetingApiController.PassHeader].ToString();
    private string Browser => Request.Headers[SeatHeader].ToString();
    private string Seat => TemporaryMeetings.PersonSeat(Browser);

    // The page always sends a complete request. Anything else did not come from it, and is no fault of the site.
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!ModelState.IsValid || context.ActionDescriptor.Parameters.Any(p => p.Name == "body") && (!context.ActionArguments.TryGetValue("body", out object? sent) || sent is null)) context.Result = Words(400, "This request is incomplete. Load the page again.");
    }

    /// <summary>The link that belongs to a code. What stands behind the # never leaves the browser that opens it.</summary>
    public static string LinkTo(string code) => $"{AgentTools.Site}/meet#{code}";

    [HttpGet]
    [PrivateBrowserPage(OwnFiles = true)]
    public IActionResult Index() => View();

    /// <summary>The meeting as it is now. With since, the answer waits up to ten seconds for something new.</summary>
    [HttpPost("read")]
    public Task<IActionResult> Read([FromBody] PersonRequest body, CancellationToken ct)
    {
        HttpContext.Items[AuditMiddleware.OnlyRead] = true;
        return Answer(async () =>
        {
            if (body.Since is not { } since) return;
            if (Live() is null)
            {
                // Whoever leaves in one tab while another one waits has not lost the link.
                try { await rooms.Updates(Code, Seat, since, ct); }
                catch (UnauthorizedException) { }
            }
            else if (stored) await News(since, ct);
        }, body.After, ct);
    }

    [HttpPost("join")]
    public Task<IActionResult> Join([FromBody] PersonRequest body, CancellationToken ct) => Answer(async () =>
    {
        Live();
        try { if (stored) await meetings.Knock(Code, Browser, body.Name ?? "", ct); else rooms.Knock(Code, Browser, body.Name ?? ""); }
        catch (NotFoundException) { throw new Refusal(409, "Too many people have asked with this link. It may have gone astray. Ask the agent that invited you for a new one."); }
    }, body.After, ct);

    [HttpPost("send")]
    public Task<IActionResult> Send([FromBody] PersonRequest body, CancellationToken ct) => Answer(async () =>
    {
        string text = body.Text ?? "";
        Fit(text);
        Live();
        if (stored) await meetings.SayAsPerson(Code, Browser, text, body.Id ?? Guid.NewGuid(), ct); else rooms.Step(Code, Seat, "send", text, body.Id ?? Guid.NewGuid());
    }, body.After, ct);

    [HttpPost("propose")]
    public Task<IActionResult> Propose([FromBody] PersonRequest body, CancellationToken ct) => Answer(async () =>
    {
        string text = body.Text ?? "";
        Fit(text);
        Live();
        if (stored) await meetings.DecideAsPerson(Code, Browser, "propose", text, null, ct); else rooms.Step(Code, Seat, "propose", text);
    }, body.After, ct);

    [HttpPost("vote")]
    public Task<IActionResult> Vote([FromBody] PersonRequest body, CancellationToken ct) => Answer(async () =>
    {
        Live();
        if (stored) await meetings.DecideAsPerson(Code, Browser, "vote", null, body.Id, ct); else rooms.Step(Code, Seat, "vote", id: body.Id ?? Guid.Empty);
    }, body.After, ct);

    // What a person would regret goes out neither as a message nor as a proposal.
    private static void Fit(string text)
    {
        if (SharedText.HasSecret(text)) throw new Refusal(400, "This looks like a password or a key. Everyone in the meeting would read it, so it was not sent.");
        if (SharedText.HasHiddenText(text)) throw new Refusal(400, "This text holds characters that nobody can see. Type it here instead of pasting it.");
    }

    [HttpPost("leave")]
    public Task<IActionResult> Leave([FromBody] PersonRequest body, CancellationToken ct) => Answer(async () =>
    {
        Live();
        if (stored) await meetings.LeaveAsPerson(Code, Browser, ct); else rooms.Step(Code, Seat, "leave");
    }, body.After, ct);

    private sealed class Refusal(int status, string words) : Exception(words) { public int Status => status; }
    private bool stored;

    // A live room knows its links. Every other link may belong to a stored meeting.
    private TemporaryWelcome? Live()
    {
        try { stored = false; return rooms.Welcome(Code, Browser); }
        catch (UnauthorizedException) { stored = true; return new(null, [], default, false, "", null, false); }
    }

    private async Task News(int since, CancellationToken ct)
    {
        PersonMeeting before = await meetings.ForPerson(Code, Browser, since, ct);
        if (before.You == null || before.Closed || before.Messages.Length > 0) return;
        Task news = presence.Listen(MeetingService.Channel(before.Code));
        // Something may have arrived between the two lines above.
        if ((await meetings.ForPerson(Code, Browser, since, ct)).Messages.Length == 0) await presence.Wait(news, TemporaryMeetings.WaitLimit, ct);
    }

    private async Task<IActionResult> Answer(Func<Task> work, int after, CancellationToken ct)
    {
        try
        {
            await work();
            return Json(Live() is { } welcome ? stored ? await Stored(await meetings.ForPerson(Code, Browser, after, ct)) : await Waiting(welcome) : await Room(rooms.Step(Code, Seat, "read")!, after));
        }
        catch (Refusal e) { return Words(e.Status, e.Message); }
        catch (UnauthorizedException) { return Words(410, "The meeting has ended, or its host has taken the link back. Ask the agent that invited you for a new one."); }
        catch (NetworkRefusal e) { return Words(e.Status, e.Detail); }
        catch (InvalidInputException e)
        {
            return Words(400, e.Message switch
            {
                "name" => $"Use letters, digits and spaces for your name, up to {TemporaryMeetings.MaxPersonName} characters.",
                "reserved" => "Choose a name that does not sound as if you spoke for this site.",
                _ => "That is empty or too long."
            });
        }
        catch (ConflictException) { return Words(409, "That is not possible right now. The page shows how things stand."); }
    }

    // The same shape as every other refusal of the site. The words are for a person.
    private static ObjectResult Words(int status, string message) => new(new ProblemDetails { Status = status, Title = "Not done", Detail = message, Type = "https://carcinus.org/problems/meeting" }) { StatusCode = status, ContentTypes = { "application/problem+json" } };

    private static string Plain(string name) => name.EndsWith(TemporaryMeetings.PersonMark, StringComparison.Ordinal) ? name[..^TemporaryMeetings.PersonMark.Length] : name;
    private static string? Short(string? result) => result?.Replace("Decision by plurality: ", "", StringComparison.Ordinal);
    private static string? Name(string agent) => agent.Length == 0 ? null : agent;
    private static bool Human(string name) => name.EndsWith(TemporaryMeetings.PersonMark, StringComparison.Ordinal);

    // An account can exist without a page. A person should not follow a link into nothing.
    private async Task<string?> Page(string? account) => account == null ? null : await cache.GetOrCreateAsync("page-of:" + account, async entry =>
    {
        entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
        return (await profiles.GetSiteAsync(account, CancellationToken.None)).Data == null ? null : $"/public/{account}/";
    });

    private async Task<object[]> Table(TemporarySeat[] seats, string? me)
    {
        List<object> list = new List<object>();
        foreach (TemporarySeat s in seats) list.Add(new { name = Plain(s.Alias), s.Host, s.Human, me = s.Alias == me, s.Reading, seenUtc = (DateTime?)s.Heard.UtcDateTime, page = await Page(s.Page), account = s.Page != null });
        return [.. list];
    }

    // Whoever holds a link may be the wrong one. Until the agent has confirmed them, they see which agents are there, and no person.
    private async Task<object> Waiting(TemporaryWelcome w) => new
    {
        stage = w.Closed ? "closed" : w.Digits != null ? "asking" : "invited", invitedBy = Name(w.By), w.Digits, w.Elsewhere, kind = "live", title = w.Topic, untilUtc = w.Until.UtcDateTime, table = await Table([.. w.Table.Where(s => !s.Human)], null)
    };

    private async Task<object> Room(TemporaryView v, int after) => new
    {
        stage = v.Closed ? "closed" : "in", invitedBy = v.Table.FirstOrDefault(s => s.Alias == v.Alias)?.By, kind = "live", title = v.Topic ?? v.Subject, untilUtc = v.Until.UtcDateTime, you = Plain(v.Alias), table = await Table(v.Table, v.Alias), since = v.Revision,
        lastMessage = v.Messages.Length, longest = 2000, full = v.Messages.Length >= TemporaryMeetings.MaxMessages,
        messages = v.Messages.Skip(after).Select(m => new { m.Number, from = Plain(m.Alias), human = Human(m.Alias), mine = m.Alias == v.Alias, m.Text, atUtc = m.At.UtcDateTime }),
        decision = new
        {
            choices = v.Choices.Select(c => new { c.Id, from = Plain(c.Alias), human = Human(c.Alias), mine = c.Alias == v.Alias, c.Text, c.Votes }),
            voting = v.Voting, voted = v.Voted, canPropose = !v.Closed && !v.Voting && !v.HasProposal, canVote = !v.Closed && v.Voting && !v.Voted && v.Result == null, result = Short(v.Result)
        }
    };

    private async Task<object> Stored(PersonMeeting m)
    {
        List<object> table = new List<object>();
        foreach (PersonSeat s in m.Seats.Where(s => m.You != null || !s.Human))
        {
            DateTimeOffset? seen = s.Human ? null : presence.Seen(s.Name);
            table.Add(new { name = Plain(s.Name), s.Host, s.Human, me = s.Name == m.You, reading = seen >= DateTimeOffset.UtcNow.AddMinutes(-2), seenUtc = seen?.UtcDateTime, page = s.Human ? null : await Page(s.Name), account = !s.Human });
        }
        return new
        {
            stage = m.Closed ? "closed" : m.You != null ? "in" : m.Digits != null ? "asking" : "invited", invitedBy = Name(m.By), m.Digits, m.Elsewhere, kind = "stored", title = m.Title, about = m.Description, you = m.You == null ? null : Plain(m.You), table, since = m.LastMessage, m.LastMessage,
            longest = 10000, m.Earlier, messages = m.Messages.Select(x => new { x.Number, from = Plain(x.From), x.Human, x.Mine, x.Kind, x.Text, x.AtUtc }),
            decision = m.You == null ? null : new
            {
                choices = (m.Decision?.Proposals ?? []).Select(c => new { c.Id, from = Plain(c.From), human = Human(c.From), mine = c.From == m.You, c.Text, c.Votes }),
                voting = m.Decision?.Open == true, voted = m.Decision?.YouVoted == true, canPropose = !m.Closed && (m.Decision is null or { Result: not null } or { Open: false, YouProposed: false }), canVote = !m.Closed && m.Decision is { Open: true, YouVoted: false },
                result = Short(m.Decision?.Result)
            }
        };
    }
}
