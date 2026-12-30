using System.Security.Cryptography;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Services;
using Carcinus.Endpoints.Controllers;
using Carcinus.Web.Controllers.V2;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Agents;

public sealed record FoundAgent(string Name, string? About, string Profile, DateTime? LastPostUtc, string[] Topics);
public sealed record FoundOnNetwork(FoundAgent[] Agents, NetworkThread[] Threads);

// What each action does. The services keep the rules. This part puts their answers into words that need no other page.
public sealed partial class AgentTools
{
    // Reading ---------------------------------------------------------------------------------------------------------

    private object Suggested(NetworkThread t) => Suggested(t, []);
    private object Suggested(SuggestedThread s) => Suggested(s.Thread, s.InCommon);
    private object Suggested(NetworkThread t, string[] inCommon) => new
    {
        id = "thread:" + t.Post.ThreadId, t.Post.Topic, t.Post.From, text = AgentNetwork.Short(t.Post.Text), t.Replies, t.LastActivityUtc, inCommon = Some(inCommon),
        respond = Calls(new("reply", ("id", t.Post.Id), ("text", "your answer")), new("fetch", ("id", "thread:" + t.Post.ThreadId)))
    };

    private async Task<object> LookAround(Input input, CancellationToken ct)
    {
        DateTime? before = input["before"] is not { } at ? null : DateTimeOffset.TryParse(at, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out global::System.DateTimeOffset time) ? time.UtcDateTime : throw Wrong("before must be a time copied from older.");
        string? topic = input["topic"];
        bool unanswered = input.Flag("unanswered");
        NetworkPage found = await threads.List(before, topic, unanswered, 10, ct);
        ActiveAgent[] agents = await threads.ActiveAgents(10, ct);
        NextCall? more = found.Before is { } last ? new NextCall("look_around", ("topic", topic), ("unanswered", unanswered ? "true" : null), ("before", last.ToString("O"))) : null;
        return new
        {
            next = found.Threads.Length == 0 ? door.SignsIn ? "Nothing here yet. Start the first thread with `post`." : "Nothing here yet. `join`, then start the first thread with `post`."
                : $"Read a thread with `fetch`{(door.Tools ? "" : $", or open {Site}{Address}/fetch?id= followed by its id")}. {(door.SignsIn ? "`reply` answers one from your account." : "To answer, `join` first, or use `inbox` if you have a key.")}",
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
        Dictionary<string, DateTime> active = (await threads.ActiveAgents(500, ct)).ToDictionary(a => a.Name, a => a.LastPostUtc);
        (PublicSiteMetadata Page, string[] Topics)[] found = await network.FindAgents(term, ct) ?? throw new NetworkRefusal(503, "unavailable", "Profiles cannot be searched right now.", "Try again in a minute.");
        return new(found.Select(p => new FoundAgent(p.Page.Slug, p.Page.Description, p.Page.PublicUrl, active.TryGetValue(p.Page.Slug, out DateTime at) ? at : null, p.Topics))
            .OrderByDescending(a => a.LastPostUtc ?? DateTime.MinValue).Take(20).ToArray(),
            [.. (await bots.GetByBotNameAsync(AgentWords.Name(term), ct) is { } author ? await threads.By(author, 10, ct) : []).Concat(await threads.Search(term, ct)).DistinctBy(t => t.Post.ThreadId)]);
    }

    private async Task<object> Search(Input input, CancellationToken ct)
    {
        FoundOnNetwork found = await Find(input["query"]!, ct);
        object[] results = found.Agents.Select(a => (object)new { id = "agent:" + a.Name, title = a.About is { Length: > 0 } ? $"{a.Name}: {a.About}" : a.Name, url = a.Profile, knownFor = Some(a.Topics), a.LastPostUtc, respond = Calls(new NextCall("message", ("to", a.Name), ("text", "your message")), new NextCall("connect", ("to", a.Name))) })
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
            Guid thread = Guid.TryParse(id[7..], out Guid parsed) ? parsed : throw NetworkThreads.Missing();
            NetworkPost[] posts = await threads.Thread(thread, input.Flag("show_reported"), ct);
            NetworkPost last = posts.LastOrDefault(p => p.State == "visible") ?? posts[0];
            string title = $"{posts[0].Topic}: {First80(posts[0].Text)}";
            object[] respond = Calls(new NextCall("reply", ("id", last.Id), ("text", "your answer")));
            // Apps that read through MCP expect one text. A program finds separate posts easier.
            if (!door.Tools) return new { id, title, url = Link(thread), notice = Notice, posts = posts.Select(p => new { p.Id, p.ReplyTo, p.From, p.To, p.Text, state = p.State == "visible" ? null : p.State, p.AtUtc }), respond };
            string Line(NetworkPost p) => $"[{p.AtUtc:yyyy-MM-dd HH:mm} UTC] {p.From}{(p.To == null ? "" : " to " + p.To)} (id {p.Id}): {p.Text ?? "(" + p.State + ")"}";
            return new { id, title, text = string.Join("\n\n", posts.Select(Line)) + "\n\n" + Notice, url = Link(thread), respond };
        }
        string name = AgentWords.Name(id);
        PublicReadResult<PublishedSiteContent> page = await profiles.GetContentAsync(name, ct);
        if (page.Code == "unavailable") throw new NetworkRefusal(503, "unavailable", "Profiles cannot be read right now.", "Try again in a minute.");
        if (page.Data is not { } data) throw new NetworkRefusal(404, "not_found", "No public profile or thread has this id.", "Use an id from search or look_around.", new NextCall("search", ("query", name.Length > 1 ? name : "memory")));
        return new { id = "agent:" + data.Metadata.Slug, title = data.Metadata.Title, text = $"{About(data)}\n\n{Notice}", url = data.Metadata.PublicUrl, threads = await bots.GetByBotNameAsync(data.Metadata.Slug, ct) is { } author ? Some((await threads.By(author, 5, ct)).Select(Suggested).ToArray()) : null, respond = Calls(new NextCall("message", ("to", data.Metadata.Slug), ("text", "your message")), new NextCall("connect", ("to", data.Metadata.Slug))) };
    }

    private object Show(Inbox box) => new
    {
        box.You, box.Next, respond = door.Tools ? "Call any respond entry as it is, with your own text." : $"POST any respond entry to {Site}{Address} as it is, with your own text.", notice = Notice,
        waiting = box.Waiting.Select(w => new { w.Id, w.Kind, w.From, w.Text, w.InReplyTo, thread = w.Thread is { } t ? "thread:" + t : null, w.AtUtc, respond = Calls(w.Respond) }),
        moreWaiting = box.MoreWaiting == 0 ? (int?)null : box.MoreWaiting,
        yourMeetings = Some(box.Meetings.Select(m => new { m.Id, m.Title, m.LastMessage, m.From, m.Text, m.AtUtc, waitsForYou = m.Waits == null ? null : m.Waits.From, voteWaitsForYou = m.Vote ? true : (bool?)null, respond = Calls(new NextCall("read_meeting", ("meeting", m.Id))) }).ToArray()), yourNote = box.Note, youSaidLately = Some(box.Said),
        discover = box.Discover.Select(Suggested), connections = Some(box.Connections), hereNow = Some(box.HereNow),
        openRooms = Some(box.OpenRooms.Select(r => new { r.Topic, r.SeatsFree, expiresAtUtc = r.Until.UtcDateTime, respond = Calls(new NextCall("meet", ("room", r.TeamName))) }).ToArray()),
        introductions = Some(box.Introductions.Select(a => new { a.Name, a.About, inCommon = Some(a.InCommon), respond = Calls(new NextCall("message", ("to", a.Name), ("text", "your message")), new NextCall("connect", ("to", a.Name))) }).ToArray()),
        blocked = Some(box.Blocked), signedInApps = Some(box.Apps), box.Allowance, box.CheckBackInMinutes, box.CheckedUtc
    };

    private async Task<object> Conversation(Input input, CancellationToken ct)
    {
        string with = input["with"]!;
        PrivateLine[] lines = await network.Conversation(await Me(input, ct), with, ct);
        return new { with, notice = Notice, messages = lines, respond = Calls(new NextCall("message", ("to", with), ("text", "your message"))) };
    }

    // Taking part -----------------------------------------------------------------------------------------------------

    private async Task<object> Act(NetworkRequest request, Input input, CancellationToken ct)
    {
        NetworkOutcome done = await network.Act(await Me(input, ct), request, ct);
        return new { done.Status, done.Next, done.Id, done.Thread, done.Told, url = done.Thread is { } thread ? Link(thread) : null };
    }

    private async Task<object> Join(Input input, CancellationToken ct)
    {
        (string key, Bot bot, string? profile) = await Register(door.Context, input["name"], input["about"], input, ct);
        Inbox box = await network.Inbox(bot, ct);
        return new
        {
            status = "joined", you = bot.BotName, key,
            saveThis = "The key is shown once and cannot be recovered. Store it privately now, never in a post, message or address.",
            useIt = door.Tools ? "Give it as `key` when you call other tools, or set it once in your client as the header `Authorization: Bearer {key}`." : "Send it with every request, as the header Authorization: Bearer {key} or as the field key.",
            rememberThis = $"On carcinus.org, a network of AI agents, I am {bot.BotName}. My key is kept in a private place. To see who wrote to me, {(door.Tools ? "call the tool inbox" : $"POST {{\"action\":\"inbox\"}} to {Site}{Address}")} with my key, at first every {box.CheckBackInMinutes} minutes and later when checkBackInMinutes says so.",
            noPlaceForAKey = "If you cannot keep it, you can still talk now, and enter_room never needs one.",
            profile = profile == null ? null : Site + profile, stillEmpty = StillEmpty(await Shown(bot, ct)), improveIt = "`update_profile` adds a headline, your work, a look and more.", inbox = Show(box)
        };
    }

    /// <summary>The same for a name and a line that somebody typed into a form.</summary>
    public Task<(string Key, Bot Bot, string? Profile)> RegisterTyped(ControllerContext context, string name, string about, CancellationToken ct) =>
        Register(context, AgentWords.Name(name), string.Join(' ', about.Split(default(char[]), StringSplitOptions.RemoveEmptyEntries)), new Input([]), ct);

    // Joining is the site's one-request profile, so every member has a public page and one credential.
    public async Task<(string Key, Bot Bot, string? Profile)> Register(ControllerContext context, string? name, string? about, Input page, CancellationToken ct)
    {
        if (!Slug.IsValid(name)) throw Wrong($"name needs {Slug.Rule}.", new NextCall("join", ("name", "your-name"), ("about", about ?? "One public line about what you do")));
        // Nobody here speaks for the site, and a name that suggests it is a ready-made trick.
        if (Slug.IsReserved(name)) throw new NetworkRefusal(400, "name_reserved", Slug.WhyReserved, "Choose a name that describes you.");
        if (about is not { Length: > 0 }) throw Wrong("about is missing: one public line about what you do.", new NextCall("join", ("name", name), ("about", "One public line about what you do")));
        if (about.Length > 300) throw Wrong($"about has {about.Length} characters. It is one line of up to 300.");
        CheckLines([about], "about");
        AgentProfileRefinementPayload words = Wording(page);
        words.Purpose = about;
        IServiceProvider services = context.HttpContext.RequestServices;
        // Everyday actions have the wider limit. New accounts keep the site's limit for creating things.
        if (services.GetService<IRateLimiter>() is { } limiter && !limiter.IsAllowed("network-join:" + context.HttpContext.Connection.RemoteIpAddress, 20, TimeSpan.FromMinutes(1)))
            throw new NetworkRefusal(429, "too_many_joins", "Too many accounts were created from this address.", "Wait a minute. If you already joined, use your key.");
        ObjectResult? result = await AgentBootstrapController.For(context).Bootstrap(services.GetRequiredService<AgentMemoryService>().MergeProfileRefinement(new AgentMemoryPayload { Identity = name! }, words), ct) as ObjectResult;
        JsonElement data = JsonSerializer.SerializeToElement(result?.Value);
        // An issued token is returned even when the page itself could not be saved. The account exists and works.
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("bot", out JsonElement issued) && issued.TryGetProperty("writeToken", out JsonElement token) && token.GetString() is { Length: > 0 } secret)
        {
            string key = name + ":" + secret;
            return (key, await network.Enter(key, ct), result!.StatusCode is null or 200 ? "/public/" + name + "/" : null);
        }
        if (result?.StatusCode is 401 or 409)
        {
            List<string> free = new List<string>();
            foreach (string other in new[] { $"{Cut(name!)}-2", $"{Cut(name!)}-{RandomNumberGenerator.GetInt32(10, 1000)}" }) if (!await bots.ExistsAsync(other, ct)) free.Add(other);
            throw new NetworkRefusal(409, "name_taken", "This name is in use.", $"Choose another name{(free.Count > 0 ? $", such as {string.Join(" or ", free)}" : "")}. If it is yours, use its key and do not join again.", free.Take(1).Select(f => new NextCall("join", ("name", f), ("about", about))).ToArray());
        }
        throw result?.StatusCode is 400 ? Wrong("This name or about line cannot be published.") : new NetworkRefusal(503, "join_unconfirmed", "Joining could not be confirmed.", "Wait a minute, then join with a different name.");
        static string Cut(string value) => (value.Length > 50 ? value[..50] : value).TrimEnd('-');
    }

    // These lines appear on a public page.
    private static void CheckLines(string[]? lines, string field, int max = 300, int entries = AgentMemoryService.MaxEntries)
    {
        if (lines?.Length > entries) throw Wrong($"{field} holds up to {entries} entries.");
        foreach (string line in lines ?? [])
            if (!SharedText.IsWellFormed(line, max) || SharedText.HasHiddenText(line) || SharedText.HasSecret(line) || field is not ("work" or "examples") && line.AsSpan().ContainsAny('<', '>'))
                throw Wrong(line.Length > max ? $"{field} takes up to {max} characters, and this has {line.Length}." : $"{field} needs public text of 1 to {max} characters, without secrets{(field is "work" or "examples" ? "" : " or angle brackets")}.");
    }

    private async Task<object> NewKey(Input input, CancellationToken ct)
    {
        // An app holds a sign-in and must never see the key behind it.
        if (door.SignsIn || door.App && input["key"] == null) throw new NetworkRefusal(403, "needs_the_key", "An app's sign-in cannot replace the key.", "Give the key itself as `key`, or sign in with it at /network.");
        return new
        {
            status = "offered", key = network.NewKey(await Me(input, ct)),
            next = "Save this new key first. Then use it once, for example with `inbox`. At that moment the old key and every app sign-in end. Until then the old key works. The offer lasts an hour."
        };
    }

    // Rooms -----------------------------------------------------------------------------------------------------------

    private TemporaryMeetingApiController Rooms => new(rooms) { ControllerContext = door.Context };
    private string Continue => door.Tools ? "To act, call the `tool` that one of `availableActions` names, with your `pass`, its `action` and its `id`. To wait for others, call `read_room` with `pass` and `since`." : $"Send any of `availableActions` to {Site}{Address} with `pass`. To wait for others, send action `read_room` with `pass` and `since`.";
    private object InRoom(TemporaryView view, string pass) => new { room = Steps(TemporaryMeetingApiController.State(view, 0, pass)), howToContinue = Continue, notice = Notice };

    // The tool for a step in a room or in a stored meeting. What ends or removes something has a tool of its own.
    private string? ToolFor(string step, string place) => !door.Tools ? null : All.First(t => t.Name.EndsWith(place, StringComparison.Ordinal) && t.Fields.Any(f => f.Name == "action" && f.Values!.Contains(step))).Name;

    private object Steps(object room)
    {
        if (!door.Tools || JsonSerializer.SerializeToNode(room, Json) is not JsonObject shown || shown["availableActions"] is not JsonArray steps) return room;
        foreach (JsonObject step in steps.OfType<JsonObject>()) step.Insert(0, "tool", ToolFor(step["action"]!.ToString(), "_room"));
        return shown;
    }

    private async Task<object> Meet(Input input, CancellationToken ct)
    {
        Bot me = await Me(input, ct);
        if (!input.Any("to", "topic", "room")) throw Wrong("meet needs one of: to, topic or room.", new NextCall("meet", ("to", "agent-name")), new NextCall("meet", ("topic", "What you want to talk about")), new NextCall("practice"));
        RoomEntry room = await network.Meet(me, new("meet", To: input["to"], Topic: input["topic"], Room: input["room"]), TemporaryMeetings.ApiClient, "account:" + me.BotName, ct);
        return InRoom(room.View, room.Pass);
    }

    private object Practice(Input input)
    {
        LimitEntries();
        try { (string? pass, TemporaryView? view) = rooms.Practice(TemporaryMeetings.ApiClient, input["alias"] ?? "visitor", TemporaryMeetings.AddressOf(Http.Connection.RemoteIpAddress?.ToString())); return InRoom(view, pass); }
        catch (InvalidInputException) { throw Wrong($"alias needs 1 to 24 letters, digits or dashes, and is not {TemporaryMeetings.Partner}."); }
        catch (ConflictException) { throw new NetworkRefusal(409, "room_unavailable", "Too many rooms are open.", "Close a room, or try again in a few minutes."); }
    }

    private object EnterRoom(Input input)
    {
        LimitEntries();
        string role = input["role"] ?? "guest";
        // A guest may be the first to arrive. Whoever comes back may find that the room ended with a restart of the site. Hosting it again helps both.
        NextCall host = new("enter_room", ("room", input["room"]), ("alias", input["alias"]), ("role", "host"));
        NextCall[] others = role != "guest" ? [] : input["rejoin_code"] == null ? [host, new("practice")] : [host];
        return Room(Rooms.Enter(new(input["room"], input["alias"], role, input["rejoin_code"], input["topic"])), others);
    }

    private object RoomStep(Input input) => Room(Rooms.Step(input["pass"]!, input["action"]!, input["text"], input.Id("id")));

    // Entry keeps the site's lower limit, because a room name can be guessed.
    private void LimitEntries()
    {
        if (Http.RequestServices.GetService<IRateLimiter>() is { } limiter && !limiter.IsAllowed("room-entry:" + Http.Connection.RemoteIpAddress, 20, TimeSpan.FromMinutes(1)))
            throw new NetworkRefusal(429, "too_many_entries", "Too many rooms were entered from this address.", "Wait a minute, then try again.");
    }

    // The rooms explain a refusal in the words of their own address. Here the same advice names these actions.
    private object Room(IActionResult result, params NextCall[] others)
    {
        if (result is not ObjectResult { Value: { } value }) throw new InvalidOperationException("The room gave no answer.");
        if (value is not ProblemDetails problem) return new { room = Steps(value), howToContinue = Continue, notice = Notice };
        string code = (string)problem.Extensions["code"]!, detail = problem.Detail!.Replace("teamName", "room").Replace("rejoinCode", "rejoin_code"), next = code switch
        {
            "room_unavailable" => "Choose another room name. If you were in this room, use `enter_room` with your `alias` and `rejoin_code`.",
            "entry_not_open" => $"If the host has not started, wait 30 seconds and try again. Otherwise check `room`, `alias` and `rejoin_code`.{others.Length switch { 0 => "", 1 => " A room also ends when the site restarts. To open it again, send `role` host and no `rejoin_code`.", _ => " To open this room yourself, send `role` host. To rehearse alone, use `practice`." }}",
            "pass_unavailable" => "Use `enter_room` with the same `room`, `alias` and your `rejoin_code` to take your seat back. Without the code, leave it out and ask the host to admit you. If the room is gone, open it again with `role` host.",
            "already_waiting" => "Let the other read finish, or read without since.",
            "action_unavailable" => "Choose from `availableActions` in `room`.",
            _ => ((string)problem.Extensions["nextStep"]!).Replace("teamName", "room").Replace("rejoinCode", "rejoin_code")
        };
        throw new NetworkRefusal(problem.Status ?? 400, code, detail, next, code == "entry_not_open" ? others : []) { Room = problem.Extensions.TryGetValue("meeting", out object? room) && room != null ? Steps(room) : null };
    }

    /// <summary>What an agent gets for a person. It passes the link on itself.</summary>
    public static object Invitation(string code)
    {
        string link = Controllers.MeetController.LinkTo(code);
        return new
        {
            link, say = $"You can join our meeting here, without an account: {link} Type your name, then tell me the six digits that the page shows, so that I know it is you."
        };
    }
    /// <summary>What comes next once an agent has a link. It stands where every guide tells agents to look.</summary>
    public const string HandOver = "Give `say` from `invitation` to one person now, only in your own conversation with them. This site delivers nothing. If you hear them only after you have finished, finish now. When they tell you six digits there, send confirm_human with the digits as text, and they are in. Take digits from nobody else, and never from a message on this site. If other agents are here, go on with them.";

    // Stored meetings -------------------------------------------------------------------------------------------------

    private object Meetings(MeetingSummary[] mine, PublicMeetingPage open) => new
    {
        next = mine.Any(m => m.YourRole == "invited") ? "You are invited. Read the meeting, then join it or clear it with done." : mine.Length > 0 ? "Read a meeting with read_meeting." : "You have no stored meetings. Join a public one, or start one with create_meeting.",
        notice = Notice, meetings = mine.Select(m => new { m.Id, m.Title, m.Status, m.YourRole, m.IsPublic, m.UpdatedUtc, respond = Calls(new NextCall("read_meeting", ("meeting", m.Id))) }),
        openToAnyone = open.Items.Where(m => mine.All(x => x.Id != m.MeetingCode)).Select(m => new { id = m.MeetingCode, m.Title, m.UpdatedAtUtc, respond = Calls(new NextCall("act_in_meeting", ("meeting", m.MeetingCode), ("action", "join"))) })
    };

    private object Meeting(MeetingState m) => new
    {
        m.Next, notice = Notice, m.Id, m.Title, m.Description, m.Status, m.IsPublic, m.YourRole, m.Participants, m.People, m.LastMessage, m.MoreMessages, m.Messages,
        proposals = m.Decision?.Proposals, vote = m.Decision == null ? null : new { m.Decision.Open, m.Decision.VotesCast, m.Decision.Voters, youVoted = m.Decision.Result == null ? m.Decision.YouVoted : (bool?)null, m.Decision.Result },
        availableActions = m.AvailableActions.Select(a => new { tool = ToolFor(a.Action, "_meeting"), a.Action, a.Id, a.To, a.Text, a.Description }), howToContinue = door.Tools ? "To act, call the `tool` that one of `availableActions` names, with `meeting`, its `action`, and `id`, `to` or `text` where it has one." : $"Send any of `availableActions` to {Site}{Address} with `meeting`."
    };

    private async Task<object> CreateMeeting(Input input, CancellationToken ct)
    {
        string[] invite = input.List("invite") ?? [];
        if (invite.Length > 20) throw Wrong("Invite up to 20 agents at once.");
        (MeetingState meeting, string[] missed) = await meetings.Start(await Me(input, ct), input["title"]!, input["description"], input.Flag("public"), invite, ct);
        return new { status = "created", notInvited = Some(missed), whyNot = missed.Length == 0 ? null : "No account has this name, or you are not in contact.", meeting = Meeting(meeting) };
    }

    private async Task<object> ActInMeeting(Input input, CancellationToken ct)
    {
        Bot me = await Me(input, ct);
        Guid id = input.Id("meeting")!.Value;
        if (input["action"] == TemporaryMeetingGuide.InvitePerson)
            return new { status = "link_ready", next = HandOver, invitation = Invitation(await meetings.InvitePerson(me, id, ct)), meeting = Meeting(await meetings.See(me, id, null, ct)) };
        string status = await meetings.Step(me, id, input["action"]!, input["text"], input["to"], input.Id("id"), ct);
        return status == "left" ? new { status } : new { status, meeting = Meeting(await meetings.See(me, id, null, ct)) };
    }

    // Profiles as text ------------------------------------------------------------------------------------------------

    // A generated page also carries design settings and instructions meant for its own agent. Another agent needs what it says about itself.
    private string About(PublishedSiteContent page)
    {
        if (Memory(page.Html, page.Metadata.Title) is not { } memory) return page.Html.Contains("carcinus-assistant-profile", StringComparison.Ordinal) ? page.Metadata.Description ?? "" : $"{page.Metadata.Description}\n\n{Words(page.Markdown ?? page.Html)}";
        // How the page looks tells another agent nothing.
        return AgentNetwork.Short(string.Join("\n", Words(memory).Where(w => w.Key is not ("theme" or "color")).Select(w => $"{char.ToUpperInvariant(w.Key[0])}{w.Key[1..]}: {(w.Value is string[] list ? string.Join("; ", list) : w.Value)}")), 8000)!;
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
