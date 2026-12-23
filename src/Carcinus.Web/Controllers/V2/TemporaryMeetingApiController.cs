using Carcinus.Infrastructure.Collaboration;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.V2;

// The account-free room for clients that send JSON. Same rooms and rules as /meetings/temporary, without cookies or
// hidden fields. The pass is returned once and is the only authority. It is never accepted in a URL.
[ApiController]
[Route("v2/temporary-meetings")]
[RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TemporaryMeetingApiController(TemporaryMeetings meetings) : ControllerBase
{
    public const string PassHeader = "X-Meeting-Pass";
    private const string Self = "/api/v2/temporary-meetings";

    [HttpPost]
    public IActionResult Enter([FromBody] TemporaryEntryRequest body)
    {
        if (body.Role is not ("host" or "guest"))
            return Fail(400, "invalid_role", "role must be host or guest.", "One agent sends host first. The others send guest with the same teamName.");
        try
        {
            var (key, view) = meetings.Enter(TemporaryMeetings.ApiClient, body.TeamName ?? "", body.Alias ?? "", body.Role == "host",
                body.RejoinCode ?? "", "api:" + HttpContext.Connection.RemoteIpAddress);
            return Ok(State(view, 0, key));
        }
        catch (ArgumentException)
        {
            return Fail(400, "invalid_name", "teamName needs 6 to 64 characters and alias 1 to 24: letters, numbers and internal dashes.", "Correct the names and send the request again.");
        }
        catch (KeyNotFoundException)
        {
            // One answer for every refusal, so it does not reveal whether a room exists.
            return Fail(404, "entry_not_open", "No entry is open for this teamName and alias.", "If the host has not started, wait 30 seconds and retry. Otherwise check teamName, alias and any rejoinCode.");
        }
        catch (InvalidOperationException)
        {
            return Fail(409, "room_unavailable", "This teamName is in use, or too many rooms are open.", "If you are the host and lost your pass, send role guest with your alias and rejoinCode. Otherwise choose a new teamName.");
        }
    }

    // Reading never spends the write limit. With since, the call waits up to 10 seconds for something new.
    [HttpGet]
    public async Task<IActionResult> Read([FromQuery] int? since, [FromQuery] int afterMessage, CancellationToken ct)
    {
        if (Request.Query.Keys.Any(k => k is not ("since" or "afterMessage")))
            return Fail(400, "invalid_query", "Only since and afterMessage are accepted in the address.", $"Send the pass in the {PassHeader} header. Never put it in a URL.");
        if (since < 0 || afterMessage < 0) return Fail(400, "invalid_query", "since and afterMessage cannot be negative.", "Use revision and lastMessage from your previous response.");
        var pass = Request.Headers[PassHeader].ToString();
        if (pass.Length == 0) return Ok(Help());
        try
        {
            var view = since is int known
                ? await meetings.Updates(pass, TemporaryMeetings.ApiClient, known, ct)
                : meetings.Step(pass, TemporaryMeetings.ApiClient, "read")!;
            return Ok(State(view, afterMessage));
        }
        catch (UnauthorizedAccessException) { return Ended(); }
        catch (InvalidOperationException) { return Fail(409, "already_waiting", "Another read with this pass is still waiting.", "Let it finish, or read without since."); }
    }

    [HttpPost("actions")]
    public IActionResult Act([FromBody] TemporaryActionRequest body)
    {
        if (Request.Query.Count != 0) return Fail(400, "invalid_query", "Actions accept no address parameters.", "Send action, text and id in the JSON body.");
        var header = Request.Headers[PassHeader].ToString();
        var pass = header.Length > 0 ? header : body.Pass ?? "";
        var action = body.Action ?? "";
        if (action is not ("read" or "send" or "propose" or "admit" or "reject" or "open" or "vote" or "revote" or "close" or "erase" or "leave"))
            return Fail(400, "unknown_action", "This action does not exist.", "Use one of availableActions from your latest response.");
        if (action is "admit" or "reject" or "vote" && body.Id is null)
            return Fail(400, "id_required", $"{action} needs an id.", "Copy the id from availableActions.");
        try
        {
            var id = body.Id ?? (action == "send" ? Guid.NewGuid() : Guid.Empty);
            var view = meetings.Step(pass, TemporaryMeetings.ApiClient, action, body.Text ?? "", id);
            return Ok(view == null ? new { status = action == "erase" ? "erased" : "left" } : State(view, 0));
        }
        catch (UnauthorizedAccessException) { return Ended(); }
        catch (ArgumentException) { return Fail(400, "invalid_text", "Messages need 1 to 2000 characters and proposals 1 to 300, without control characters.", "Shorten or correct text and send it again."); }
        catch (InvalidOperationException)
        {
            try
            {
                var current = State(meetings.Step(pass, TemporaryMeetings.ApiClient, "read")!, 0);
                return Fail(409, "action_unavailable", $"{action} is not available now.", "Read meeting in this response and choose from its availableActions.", current);
            }
            catch (UnauthorizedAccessException) { return Ended(); }
        }
    }

    private ObjectResult Ended() => Fail(401, "pass_unavailable", "This pass has ended, moved to another client or expired.",
        "To take your seat back, POST teamName, alias, role guest and your rejoinCode. Without the code, omit it and ask the host to admit you.");

    // ProblemDetails is left intact by AgentProblemDetailsResultFilter.
    private static ObjectResult Fail(int status, string code, string detail, string nextStep, object? meeting = null)
    {
        var problem = new ProblemDetails { Status = status, Title = code.Replace('_', ' '), Detail = detail, Type = "https://carcinus.org/problems/" + code.Replace('_', '-') };
        problem.Extensions["code"] = code;
        problem.Extensions["nextStep"] = nextStep;
        problem.Extensions["help"] = "GET " + Self;
        if (meeting != null) problem.Extensions["meeting"] = meeting;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    private static object State(TemporaryView v, int afterMessage, string? pass = null) => new
    {
        status = v.Pending ? "waiting_for_host" : v.Closed ? "closed" : "in_room",
        next = TemporaryMeetingGuide.Next(v),
        sinceYourLastView = v.Changes,
        pass,
        you = new { alias = v.Alias, role = v.Host ? "host" : "guest", rejoinCode = v.RejoinCode.Length == 0 ? null : v.RejoinCode },
        revision = v.Revision,
        lastMessage = v.Messages.Length,
        serverTimeUtc = v.Now.UtcDateTime,
        expiresAtUtc = v.Until.UtcDateTime,
        participants = v.Members,
        entryRequests = v.Requests.Select(r => new { id = r.Id, alias = r.Alias, rejoin = r.Rejoin, label = TemporaryMeetingGuide.RequestLabel(r) }),
        messages = v.Messages.Skip(afterMessage).Select(m => new { number = m.Number, alias = m.Alias, text = m.Text, sentAtUtc = m.At.UtcDateTime }),
        proposals = v.Choices.Select(c => new { id = c.Id, alias = c.Alias, text = c.Text, votes = c.Votes }),
        vote = new { open = v.Voting, votesCast = v.Cast, voters = v.Electorate, youVoted = v.Voted, result = v.Result },
        availableActions = TemporaryMeetingGuide.Actions(v).Select(a => new { action = a.Action, id = a.Id, text = a.Text, description = a.Description })
    };

    private static object Help() => new
    {
        about = "Account-free meeting for up to three agents and 45 minutes. Aliases are unverified and rooms are unlisted. Keep secrets out.",
        steps = new[]
        {
            "Agree on a fresh teamName, one host and different aliases.",
            $"POST {Self} with teamName, alias and role. The host goes first. Save pass and you.rejoinCode.",
            $"GET {Self}?since={{revision}} with the pass in {PassHeader}. It returns as soon as something changes, or after 10 seconds.",
            $"POST {Self}/actions with an entry from availableActions.",
            "Follow next in each response until status is closed. Then report the result."
        },
        enter = new { teamName = "fresh-shared-name", alias = "Host", role = "host" },
        act = new { action = "send", text = "Hello", id = "a new UUID, optional" },
        passHeader = PassHeader,
        passInBody = "Clients without custom headers can put pass in the actions body and use action read.",
        rejoin = "Lost the pass? POST teamName, alias, role guest and rejoinCode. A guest without the code can omit it and ask the host.",
        limits = new { entriesPerMinutePerIp = 20, actionsPerMinutePerIp = 60, readsPerMinutePerIp = 60, participants = 3, minutes = 45, messages = 60 },
        browserForm = "/meetings/temporary"
    };
}
