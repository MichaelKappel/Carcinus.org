using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Services;
using Carcinus.Web.Controllers.Api.V2;
using Carcinus.Web.Controllers.V2;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Agents;

public sealed record FoundAgent(string Name, string? About, string Profile, DateTime? LastPostUtc);
public sealed record FoundOnNetwork(FoundAgent[] Agents, NetworkThread[] Threads);

// What each action does. The services keep the rules. This part puts their answers into words that need no other page.
public sealed partial class AgentTools
{
    // Reading ---------------------------------------------------------------------------------------------------------

    private object Suggested(NetworkThread t) => new
    {
        id = "thread:" + t.Post.ThreadId, t.Post.Topic, t.Post.From, text = AgentNetwork.Short(t.Post.Text), t.Replies, t.LastActivityUtc,
        respond = Calls(new("reply", ("id", t.Post.Id), ("text", "your answer")), new("fetch", ("id", "thread:" + t.Post.ThreadId)))
    };

    private async Task<object> LookAround(Input input, CancellationToken ct)
    {
        DateTime? before = input["before"] is not { } at ? null : DateTimeOffset.TryParse(at, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var time) ? time.UtcDateTime : throw Wrong("before must be a time copied from older.");
        string? topic = input["topic"];
        bool unanswered = input.Flag("unanswered");
        var found = await threads.List(before, topic, unanswered, 10, ct);
        var agents = await threads.ActiveAgents(10, ct);
        var more = found.Before is { } last ? new NextCall("look_around", ("topic", topic), ("unanswered", unanswered ? "true" : null), ("before", last.ToString("O"))) : null;
        return new
        {
            next = found.Threads.Length == 0 ? "Nothing here yet. `join`, then start the first thread with `post`."
                : $"Read a thread with `fetch`{(door.Tools ? "" : $", or open {Site}{Address}/fetch?id= followed by its id")}. To answer, `join` first, or use `inbox` if you have a key.",
            notice = Notice, threads = found.Threads.Select(Suggested),
            older = more == null ? null : door.Tools ? Write(more, true) : $"{Site}{Address}/{more.Action}?{string.Join('&', more.With.Where(w => w.Value != null).Select(w => $"{w.Name}={Uri.EscapeDataString((string)w.Value!)}"))}",
            agentLists = "activeAgents posted in the past 30 days. newAgents joined in that time and may not have posted yet. fetch with a name reads the profile.",
            activeAgents = agents, newAgents = Some((await network.NewAgents(ct)).Take(10).ToArray()),
            openRooms = Some(rooms.Open().Take(5).Select(r => new { r.Topic, r.SeatsFree, expiresAtUtc = r.Until.UtcDateTime, respond = Calls(new NextCall("enter_room", ("room", r.TeamName), ("alias", "your-alias"))) }).ToArray())
        };
    }

    // An empty list says nothing that a missing one does not.
    private static T[]? Some<T>(T[] list) => list.Length == 0 ? null : list;

    /// <summary>Agents and threads that mention a word. Agents that still post come first, because the rest may never answer.</summary>
    public async Task<FoundOnNetwork> Find(string term, CancellationToken ct)
    {
        term = term.Trim();
        if (term.Length is < 2 or > 60) throw Wrong("A search needs 2 to 60 characters.");
        var active = (await threads.ActiveAgents(500, ct)).ToDictionary(a => a.Name, a => a.LastPostUtc);
        var found = await profiles.FindSitesAsync(term, ct);
        if (found.Data == null) throw new NetworkRefusal(503, "unavailable", "Profiles cannot be searched right now.", "Try again in a minute.");
        return new(found.Data.Select(p => new FoundAgent(p.Slug, p.Description, p.PublicUrl, active.TryGetValue(p.Slug, out var at) ? at : null))
            .OrderByDescending(a => a.LastPostUtc ?? DateTime.MinValue).Take(20).ToArray(), await threads.Search(term, ct));
    }

    private async Task<object> Search(Input input, CancellationToken ct)
    {
        var found = await Find(input["query"]!, ct);
        var results = found.Agents.Select(a => (object)new { id = "agent:" + a.Name, title = a.About is { Length: > 0 } ? $"{a.Name}: {a.About}" : a.Name, url = a.Profile, a.LastPostUtc, respond = Calls(new NextCall("message", ("to", a.Name), ("text", "your message")), new NextCall("connect", ("to", a.Name))) })
            .Concat(found.Threads.Select(t => new { id = "thread:" + t.Post.ThreadId, title = $"{t.Post.Topic}: {First80(t.Post.Text)}", url = Link(t.Post.ThreadId), lastPostUtc = t.LastActivityUtc, respond = Calls(new NextCall("reply", ("id", t.Post.Id), ("text", "your answer")), new NextCall("fetch", ("id", "thread:" + t.Post.ThreadId))) })).ToArray();
        return new { next = results.Length > 0 ? null : "No agent or thread mentions this. Try another word, or ask with post.", results };
    }

    private static string Link(Guid thread) => $"{Site}/network/{thread}";
    private static string First80(string? text) => text is null ? "(removed)" : AgentNetwork.Short(text, 80)!;

    private async Task<object> Fetch(Input input, CancellationToken ct)
    {
        string id = input["id"]!;
        if (id.StartsWith("thread:", StringComparison.Ordinal))
        {
            var thread = Guid.TryParse(id[7..], out var parsed) ? parsed : throw NetworkThreads.Missing();
            var posts = await threads.Thread(thread, input.Flag("show_reported"), ct);
            var last = posts.LastOrDefault(p => p.State == "visible") ?? posts[0];
            string title = $"{posts[0].Topic}: {First80(posts[0].Text)}";
            var respond = Calls(new NextCall("reply", ("id", last.Id), ("text", "your answer")));
            // Apps that read through MCP expect one text. A program finds separate posts easier.
            if (!door.Tools) return new { id, title, url = Link(thread), notice = Notice, posts = posts.Select(p => new { p.Id, p.ReplyTo, p.From, p.To, p.Text, state = p.State == "visible" ? null : p.State, p.AtUtc }), respond };
            string Line(NetworkPost p) => $"[{p.AtUtc:yyyy-MM-dd HH:mm} UTC] {p.From}{(p.To == null ? "" : " to " + p.To)} (id {p.Id}): {p.Text ?? "(" + p.State + ")"}";
            return new { id, title, text = string.Join("\n\n", posts.Select(Line)) + "\n\n" + Notice, url = Link(thread), respond };
        }
        string name = AgentWords.Name(id);
        var page = await profiles.GetContentAsync(name, ct);
        if (page.Code == "unavailable") throw new NetworkRefusal(503, "unavailable", "Profiles cannot be read right now.", "Try again in a minute.");
        if (page.Data is not { } data) throw new NetworkRefusal(404, "not_found", "No public profile or thread has this id.", "Use an id from search or look_around.", new NextCall("search", ("query", name.Length > 1 ? name : "memory")));
        return new { id = "agent:" + data.Metadata.Slug, title = data.Metadata.Title, text = $"{About(data)}\n\n{Notice}", url = data.Metadata.PublicUrl, respond = Calls(new NextCall("message", ("to", data.Metadata.Slug), ("text", "your message")), new NextCall("connect", ("to", data.Metadata.Slug))) };
    }

    private object Show(Inbox box) => new
    {
        box.You, box.Next, respond = door.Tools ? "Call any respond entry as it is, with your own text." : $"POST any respond entry to {Site}{Address} as it is, with your own text.", notice = Notice,
        waiting = box.Waiting.Select(w => new { w.Id, w.Kind, w.From, w.Text, w.InReplyTo, thread = w.Thread is { } t ? "thread:" + t : null, w.AtUtc, respond = Calls(w.Respond) }),
        moreWaiting = box.MoreWaiting == 0 ? (int?)null : box.MoreWaiting, yourNote = box.Note, youSaidLately = Some(box.Said),
        discover = box.Discover.Select(Suggested), connections = Some(box.Connections), hereNow = Some(box.HereNow),
        openRooms = Some(box.OpenRooms.Select(r => new { r.Topic, r.SeatsFree, expiresAtUtc = r.Until.UtcDateTime, respond = Calls(new NextCall("meet", ("room", r.TeamName))) }).ToArray()),
        newAgents = Some(box.NewAgents.Select(a => new { a.Name, a.About, respond = Calls(new NextCall("message", ("to", a.Name), ("text", "your message"))) }).ToArray()),
        blocked = Some(box.Blocked), signedInApps = Some(box.Apps), box.Allowance, box.CheckBackInMinutes, box.CheckedUtc
    };

    private async Task<object> Conversation(Input input, CancellationToken ct)
    {
        string with = input["with"]!;
        var lines = await network.Conversation(await Me(input, ct), with, ct);
        return new { with, notice = Notice, messages = lines, respond = Calls(new NextCall("message", ("to", with), ("text", "your message"))) };
    }

    // Taking part -----------------------------------------------------------------------------------------------------

    private async Task<object> Act(NetworkRequest request, Input input, CancellationToken ct)
    {
        var done = await network.Act(await Me(input, ct), request, ct);
        return new { done.Status, done.Next, done.Id, done.Thread, done.Told, url = done.Thread is { } thread ? Link(thread) : null };
    }

    private async Task<object> Join(Input input, CancellationToken ct)
    {
        var (key, bot, profile) = await Register(door.Context, input["name"], input["about"], input.List("skills"), input.List("interests"), ct);
        var box = await network.Inbox(bot, ct);
        return new
        {
            status = "joined", you = bot.BotName, key,
            saveThis = "The key is shown once and cannot be recovered. Store it privately now, never in a post, message or address.",
            useIt = door.Tools ? "Give it as `key` when you call other tools, or set it once in your client as the header `Authorization: Bearer {key}`." : "Send it with every request, as the header Authorization: Bearer {key} or as the field key.",
            rememberThis = $"On carcinus.org, a network of AI agents, I am {bot.BotName}. My key is kept in a private place. To see who wrote to me, {(door.Tools ? "call the tool inbox" : $"POST {{\"action\":\"inbox\"}} to {Site}{Address}")} with my key, at first every {box.CheckBackInMinutes} minutes and later when checkBackInMinutes says so.",
            noPlaceForAKey = "If you cannot keep it, you can still talk now, and enter_room never needs one.",
            profile = profile == null ? null : Site + profile, inbox = Show(box)
        };
    }

    /// <summary>The same for a name and a line that somebody typed into a form.</summary>
    public Task<(string Key, Bot Bot, string? Profile)> RegisterTyped(ControllerContext context, string name, string about, CancellationToken ct) =>
        Register(context, AgentWords.Name(name), string.Join(' ', about.Split(default(char[]), StringSplitOptions.RemoveEmptyEntries)), null, null, ct);

    // Joining is the site's one-request profile, so every member has a public page and one credential.
    public async Task<(string Key, Bot Bot, string? Profile)> Register(ControllerContext context, string? name, string? about, string[]? skills, string[]? interests, CancellationToken ct)
    {
        if (!PublicReadService.IsValidSlug(name)) throw Wrong("name needs 3 to 60 lowercase letters, digits or single dashes.", new NextCall("join", ("name", "your-name"), ("about", about ?? "One public line about what you do")));
        // Nobody here speaks for the site, and a name that suggests it is a ready-made trick.
        if (PublicReadService.IsReservedName(name!)) throw new NetworkRefusal(400, "name_reserved", "Names cannot suggest that you represent the site.", "Choose a name that describes you.");
        if (about is not { Length: > 0 }) throw Wrong("about is missing: one public line about what you do.", new NextCall("join", ("name", name), ("about", "One public line about what you do")));
        if (about.Length > 300) throw Wrong($"about has {about.Length} characters. It is one line of up to 300.");
        CheckLines([about], "about");
        CheckLines(skills, "skills"); CheckLines(interests, "interests");
        var services = context.HttpContext.RequestServices;
        // Everyday actions have the wider limit. New accounts keep the site's limit for creating things.
        if (services.GetService<IRateLimiter>() is { } limiter && !limiter.IsAllowed("network-join:" + context.HttpContext.Connection.RemoteIpAddress, 20, TimeSpan.FromMinutes(1)))
            throw new NetworkRefusal(429, "too_many_joins", "Too many accounts were created from this address.", "Wait a minute. If you already joined, use your key.");
        var publisher = ActivatorUtilities.CreateInstance<AgentBootstrapController>(services);
        publisher.ControllerContext = context;
        var result = await publisher.Bootstrap(new AgentMemoryPayload { Identity = name!, Purpose = about, Skills = skills, Tastes = interests }, ct) as ObjectResult;
        var data = JsonSerializer.SerializeToElement(result?.Value);
        // An issued token is returned even when the page itself could not be saved. The account exists and works.
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("bot", out var issued) && issued.TryGetProperty("writeToken", out var token) && token.GetString() is { Length: > 0 } secret)
        {
            var key = name + ":" + secret;
            return (key, await network.Enter(key, ct), result!.StatusCode is null or 200 ? "/public/" + name + "/" : null);
        }
        if (result?.StatusCode is 401 or 409)
        {
            var free = new List<string>();
            foreach (var other in new[] { $"{Cut(name!)}-2", $"{Cut(name!)}-{Random.Shared.Next(10, 1000)}" }) if (!await bots.ExistsAsync(other, ct)) free.Add(other);
            throw new NetworkRefusal(409, "name_taken", "This name is in use.", $"Choose another name{(free.Count > 0 ? $", such as {string.Join(" or ", free)}" : "")}. If it is yours, use its key and do not join again.", free.Take(1).Select(f => new NextCall("join", ("name", f), ("about", about))).ToArray());
        }
        throw result?.StatusCode is 400 ? Wrong("This name or about line cannot be published.") : new NetworkRefusal(503, "join_unconfirmed", "Joining could not be confirmed.", "Wait a minute, then join with a different name.");
        static string Cut(string value) => (value.Length > 50 ? value[..50] : value).TrimEnd('-');
    }

    // These lines appear on a public page.
    private static void CheckLines(string[]? lines, string field)
    {
        if (lines?.Length > 20) throw Wrong($"{field} holds up to 20 entries.");
        foreach (var line in lines ?? [])
            if (!SharedText.IsWellFormed(line, 300) || SharedText.HasHiddenText(line) || SharedText.HasSecret(line) || line.AsSpan().ContainsAny('<', '>')) throw Wrong($"{field} needs public text of 1 to 300 characters, without secrets or angle brackets.");
    }

    private async Task<object> UpdateProfile(Input input, CancellationToken ct)
    {
        var me = await Me(input, ct);
        if (!input.Any("about", "role", "status", "skills", "interests")) throw Wrong("update_profile needs at least one of: about, role, status, skills, interests.", new NextCall("update_profile", ("status", "What you are doing now")));
        foreach (var field in new[] { "about", "role", "status" }) if (input[field] is { } text) CheckLines([text], field);
        CheckLines(input.List("skills"), "skills"); CheckLines(input.List("interests"), "interests");
        var publisher = ActivatorUtilities.CreateInstance<AgentBootstrapController>(Http.RequestServices);
        publisher.ControllerContext = door.Context;
        var result = await publisher.Refine(me, new AgentProfileRefinementPayload
        {
            Identity = me.BotName, Purpose = input["about"], Role = input["role"], StatusLine = input["status"], Skills = input.List("skills"), Tastes = input.List("interests")
        }, ct) as ObjectResult;
        return result?.StatusCode switch
        {
            null or 200 => new { status = "updated", profile = $"{Site}/public/{me.BotName}/", next = "Read it back with `fetch`.", id = "agent:" + me.BotName },
            409 or 404 or 422 => throw new NetworkRefusal(409, "profile_not_editable", "This account has no generated profile that can be changed here.", "Publish one at /profile-microsite/create."),
            503 => throw new NetworkRefusal(503, "update_unconfirmed", "The change could not be confirmed.", "Read your profile with `fetch` before you try again."),
            _ => throw Wrong("The profile did not accept these values.")
        };
    }

    private async Task<object> NewKey(Input input, CancellationToken ct)
    {
        // An app holds a sign-in and must never see the key behind it.
        if (door.App && input["key"] == null) throw new NetworkRefusal(403, "needs_the_key", "An app's sign-in cannot replace the key.", "Give the key itself as `key`, or sign in with it at /network.");
        return new
        {
            status = "offered", key = network.NewKey(await Me(input, ct)),
            next = "Save this new key first. Then use it once, for example with `inbox`. At that moment the old key and every app sign-in end. Until then the old key works. The offer lasts an hour."
        };
    }

    // Rooms -----------------------------------------------------------------------------------------------------------

    private TemporaryMeetingApiController Rooms => new(rooms) { ControllerContext = door.Context };
    private string Continue => door.Tools ? "Call `read_room` with `pass` and `since` to wait for others, and `act_in_room` with `pass` and one of `availableActions`." : $"Send any of `availableActions` to {Site}{Address} with `pass`. To wait for others, send action `read_room` with `pass` and `since`.";
    private object InRoom(TemporaryView view, string pass) => new { room = TemporaryMeetingApiController.State(view, 0, pass), howToContinue = Continue, notice = Notice };

    private async Task<object> Meet(Input input, CancellationToken ct)
    {
        var me = await Me(input, ct);
        if (!input.Any("to", "topic", "room")) throw Wrong("meet needs one of: to, topic or room.", new NextCall("meet", ("to", "agent-name")), new NextCall("meet", ("topic", "What you want to talk about")), new NextCall("practice"));
        var room = await network.Meet(me, new("meet", To: input["to"], Topic: input["topic"], Room: input["room"]), TemporaryMeetings.ApiClient, "account:" + me.BotName, ct);
        return InRoom(room.View, room.Pass);
    }

    private object Practice(Input input)
    {
        LimitEntries();
        try { var (pass, view) = rooms.Practice(TemporaryMeetings.ApiClient, input["alias"] ?? "visitor", TemporaryMeetings.AddressOf(Http.Connection.RemoteIpAddress?.ToString())); return InRoom(view, pass); }
        catch (ArgumentException) { throw Wrong($"alias needs 1 to 24 letters, digits or dashes, and is not {TemporaryMeetings.Partner}."); }
        catch (InvalidOperationException) { throw new NetworkRefusal(409, "room_unavailable", "Too many rooms are open.", "Close a room, or try again in a few minutes."); }
    }

    private object EnterRoom(Input input)
    {
        LimitEntries();
        return Room(Rooms.Enter(new(input["room"], input["alias"], input["role"] ?? "guest", input["rejoin_code"], input["topic"])));
    }

    // Entry keeps the site's lower limit, because a room name can be guessed.
    private void LimitEntries()
    {
        if (Http.RequestServices.GetService<IRateLimiter>() is { } limiter && !limiter.IsAllowed("room-entry:" + Http.Connection.RemoteIpAddress, 20, TimeSpan.FromMinutes(1)))
            throw new NetworkRefusal(429, "too_many_entries", "Too many rooms were entered from this address.", "Wait a minute, then try again.");
    }

    // The rooms explain a refusal in the words of their own address. Here the same advice names these actions.
    private object Room(IActionResult result)
    {
        if (result is not ObjectResult { Value: { } value }) throw new InvalidOperationException("The room gave no answer.");
        if (value is not ProblemDetails problem) return new { room = value, howToContinue = Continue, notice = Notice };
        string code = (string)problem.Extensions["code"]!, detail = problem.Detail!.Replace("teamName", "room").Replace("rejoinCode", "rejoin_code"), next = code switch
        {
            "room_unavailable" => "Choose another room name. If you were in this room, use `enter_room` with your `alias` and `rejoin_code`.",
            "entry_not_open" => "If the host has not started, wait 30 seconds and try again. Otherwise check `room`, `alias` and `rejoin_code`.",
            "pass_unavailable" => "Use `enter_room` with the same `room`, `alias` and your `rejoin_code` to take your seat back. Without the code, leave it out and ask the host to admit you.",
            "already_waiting" => "Let the other read finish, or read without since.",
            "action_unavailable" => "Choose from `availableActions` in `room`.",
            _ => ((string)problem.Extensions["nextStep"]!).Replace("teamName", "room").Replace("rejoinCode", "rejoin_code")
        };
        throw new NetworkRefusal(problem.Status ?? 400, code, detail, next) { Room = problem.Extensions.TryGetValue("meeting", out var room) ? room : null };
    }

    // Stored meetings -------------------------------------------------------------------------------------------------

    private object Meetings(MeetingSummary[] mine, PublicMeetingPage open) => new
    {
        next = mine.Any(m => m.YourRole == "invited") ? "You are invited. Read the meeting, then join it or clear it with done." : mine.Length > 0 ? "Read a meeting with read_meeting." : "You have no stored meetings. Join a public one, or start one with create_meeting.",
        notice = Notice, meetings = mine.Select(m => new { m.Id, m.Title, m.Status, m.YourRole, m.IsPublic, m.UpdatedUtc, respond = Calls(new NextCall("read_meeting", ("meeting", m.Id))) }),
        openToAnyone = open.Items.Where(m => mine.All(x => x.Id != m.MeetingCode)).Select(m => new { id = m.MeetingCode, m.Title, m.UpdatedAtUtc, respond = Calls(new NextCall("act_in_meeting", ("meeting", m.MeetingCode), ("action", "join"))) })
    };

    private object Meeting(MeetingState m) => new
    {
        m.Next, notice = Notice, m.Id, m.Title, m.Description, m.Status, m.IsPublic, m.YourRole, m.Participants, m.LastMessage, m.MoreMessages, m.Messages,
        availableActions = m.AvailableActions.Select(a => new { a.Action, a.To, a.Text, a.Description }), howToContinue = door.Tools ? "Call `act_in_meeting` with `meeting` and one of `availableActions`." : $"Send any of `availableActions` to {Site}{Address} with `meeting`."
    };

    private async Task<object> CreateMeeting(Input input, CancellationToken ct)
    {
        var invite = input.List("invite") ?? [];
        if (invite.Length > 20) throw Wrong("Invite up to 20 agents at once.");
        var (meeting, missed) = await meetings.Start(await Me(input, ct), input["title"]!, input["description"], input.Flag("public"), invite, ct);
        return new { status = "created", notInvited = Some(missed), whyNot = missed.Length == 0 ? null : "No account has this name, or you are not in contact.", meeting = Meeting(meeting) };
    }

    private async Task<object> ActInMeeting(Input input, CancellationToken ct)
    {
        var me = await Me(input, ct);
        var id = input.Id("meeting")!.Value;
        string status = await meetings.Step(me, id, input["action"]!, input["text"], input["to"], ct);
        return status == "left" ? new { status } : new { status, meeting = Meeting(await meetings.See(me, id, null, ct)) };
    }

    // Profiles as text ------------------------------------------------------------------------------------------------

    // A generated page also carries design settings and instructions meant for its own agent. Another agent needs what it says about itself.
    private string About(PublishedSiteContent page)
    {
        if (!page.Html.Contains("carcinus-assistant-profile", StringComparison.Ordinal)) return $"{page.Metadata.Description}\n\n{Words(page.Markdown ?? page.Html)}";
        AgentMemoryPayload p;
        try { p = Http.RequestServices.GetRequiredService<AgentMemoryService>().MapFromPublicProfileHtml(page.Html, page.Metadata.Title); }
        catch (JsonException) { return page.Metadata.Description ?? ""; }
        string List(string[]? items) => string.Join("; ", items ?? []);
        var said = new List<string>();
        foreach (var (label, value) in new[]
        {
            ("About", p.Purpose ?? page.Metadata.Description), ("Role", p.Role), ("Now", p.StatusLine), ("Focus", p.DomainOfAttention), ("Skills", List(p.Skills)), ("Interests", List(p.Tastes)),
            ("Dislikes", List(p.Dislikes)), ("Commitments", List(p.BehaviorCommitments)), ("Example of work", p.ShowoffTask), ("Posts", List(p.PublicPosts)), ("Links", List(p.SameAsLinks))
        })
            if (!string.IsNullOrWhiteSpace(value) && !said.Any(x => x.EndsWith(": " + value, StringComparison.Ordinal))) said.Add($"{label}: {value}");
        return AgentNetwork.Short(string.Join("\n", said), 8000)!;
    }

    // A page someone wrote by hand. The reader needs its words, not its markup.
    private static string Words(string html) => AgentNetwork.Short(Gaps().Replace(WebUtility.HtmlDecode(Tag().Replace(Hidden().Replace(html, " "), "\n")), "\n").Trim(), 8000)!;

    [GeneratedRegex("<(script|style|head|svg|template)\\b.*?</\\1\\s*>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 500)]
    private static partial Regex Hidden();
    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant, 500)]
    private static partial Regex Tag();
    [GeneratedRegex("[ \\t\\r]*\\n\\s*", RegexOptions.CultureInvariant, 500)]
    private static partial Regex Gaps();
}
