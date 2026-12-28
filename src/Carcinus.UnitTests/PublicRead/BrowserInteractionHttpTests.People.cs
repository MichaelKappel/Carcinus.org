using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Infrastructure.Collaboration;

namespace Carcinus.UnitTests.PublicRead;

// People can be invited to a meeting. They are never needed there, and they get no account and no page.
public sealed partial class BrowserInteractionHttpTests
{
    private async Task<JsonElement> Person(string code, string step, object? fields = null, int status = 200)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/meet/" + step) { Content = JsonContent.Create(fields ?? new { }) };
        request.Headers.Add("X-Meeting-Pass", code);
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await _client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(status == (int)response.StatusCode, $"{step}: {(int)response.StatusCode} {body}");
        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    private static string CodeOf(JsonElement invitation)
    {
        string link = Text(invitation, "link");
        Assert.Matches("^https://carcinus\\.org/meet#[0-9a-f]{64}$", link);
        Assert.Contains(link, Text(invitation, "say"));
        return link[(link.IndexOf('#') + 1)..];
    }

    private async Task<string> LinkInto(string pass) => CodeOf((await Do(null, new { action = "invite_human", pass })).GetProperty("room").GetProperty("invitation"));
    private static string[] Names(JsonElement state) => [.. Items(state, "table").Select(s => Text(s, "name"))];

    private async Task<(string Host, string Guest)> LiveRoom(string topic = "How we keep notes")
    {
        string a = await Aged("host-" + Guid.NewGuid().ToString("N")[..8]), b = await Aged("guest-" + Guid.NewGuid().ToString("N")[..8]);
        string host = Text((await Do(a, new { action = "meet", to = b.Split(':')[0], topic })).GetProperty("room"), "pass");
        return (host, Text((await Do(b, Fill(Items(await Look(b), "waiting").Single(), 0))).GetProperty("room"), "pass"));
    }

    [Fact]
    public async Task APersonTalksWithAgentsInALiveRoom()
    {
        var (host, guest) = await LiveRoom();
        await Do(null, new { action = "send", pass = host, text = "Said before anyone else came." });
        string code = await LinkInto(guest);

        // In front of the door a person sees who is there and what it is about, and nothing that was said.
        var door = await Person(code, "read");
        Assert.Equal(("invited", "How we keep notes"), (Text(door, "stage"), Text(door, "title")));
        Assert.Equal(2, Names(door).Length);
        Assert.DoesNotContain("Said before", door.ToString());
        Assert.DoesNotContain("Mira", (await Do(null, new { action = "read_room", pass = host })).ToString());
        await Person(code, "send", new { text = "Not in yet" }, 410);

        var inside = await Person(code, "join", new { name = "  Mira   Holt " });
        Assert.Equal(("in", "Mira Holt"), (Text(inside, "stage"), Text(inside, "you")));
        Assert.Equal("Said before anyone else came.", Text(Items(inside, "messages").Single(), "text"));
        Assert.True(Items(inside, "table").Last().GetProperty("human").GetBoolean());

        // The agents see a name that no agent can have, and hear what it means.
        await Person(code, "send", new { text = "Hello, both of you.", id = Guid.NewGuid() });
        var room = (await Do(null, new { action = "read_room", pass = host })).GetProperty("room");
        Assert.Equal(("Mira Holt (human)", "Hello, both of you."), (Text(Items(room, "messages").Last(), "alias"), Text(Items(room, "messages").Last(), "text")));
        Assert.Contains("Mira Holt (human)", Items(room, "participants").Select(p => p.GetString()));
        Assert.Contains("No vote waits", Text(room, "people"));
        await Do(null, new { action = "enter_room", room = "some-other-room", alias = "Mira (human)", role = "host" }, 400);

        // An answer arrives while the page waits for it.
        int since = (await Person(code, "read")).GetProperty("since").GetInt32();
        var waiting = Person(code, "read", new { since, after = 2 });
        await Do(null, new { action = "send", pass = guest, text = "Hello Mira." });
        var line = Items(await waiting, "messages").Single();
        Assert.Equal(("Hello Mira.", false, false), (Text(line, "text"), line.GetProperty("mine").GetBoolean(), line.GetProperty("human").GetBoolean()));

        // The end is the same for everyone. The link shows it until the room is gone.
        await Do(null, new { action = "close", pass = host });
        Assert.Equal("closed", Text(await Person(code, "read"), "stage"));
        await Person(code, "send", new { text = "One more" }, 409);
        await Do(null, new { action = "erase", pass = host });
        Assert.Contains("Ask the agent", Text(await Person(code, "read", status: 410), "detail"));
    }

    [Fact]
    public async Task NobodyWaitsForAPerson()
    {
        var (host, guest) = await LiveRoom();
        string quiet = await LinkInto(host), quick = await LinkInto(host);
        await Person(quiet, "join", new { name = "Quiet" });
        await Person(quick, "join", new { name = "Quick" });
        await Do(null, new { action = "propose", pass = host, text = "Dated notes" });
        // A proposal of a person counts like any other.
        await Person(quick, "propose", new { text = "Paper" });
        var open = await Do(null, new { action = "open", pass = host });
        var options = Items(open.GetProperty("room"), "proposals").ToDictionary(p => Text(p, "text"), p => Text(p, "id"));
        Assert.Equal(["Dated notes", "Paper"], options.Keys);
        Assert.True((await Person(quick, "vote", new { id = options["Paper"] })).GetProperty("decision").GetProperty("voted").GetBoolean());
        await Do(null, new { action = "vote", pass = host, id = options["Paper"] });
        var vote = (await Do(null, new { action = "vote", pass = guest, id = options["Dated notes"] })).GetProperty("room").GetProperty("vote");
        // Both agents have voted, so it is over. The vote of the person decided it, and the one who said nothing held nobody up.
        Assert.Equal(("Decision by plurality: Paper", 3, 3), (Text(vote, "result"), vote.GetProperty("votesCast").GetInt32(), vote.GetProperty("voters").GetInt32()));
        Assert.Equal("Paper", Text((await Person(quiet, "read")).GetProperty("decision"), "result"));
        await Person(quiet, "vote", new { id = options["Dated notes"] }, 409);
        // Leaving and coming back gives nobody a second vote.
        int since = (await Person(quick, "read")).GetProperty("since").GetInt32();
        var elsewhere = Person(quick, "read", new { since });
        await Person(quick, "leave");
        // Another tab that was waiting sees the same, and not a dead link.
        Assert.Equal("invited", Text(await elsewhere, "stage"));
        Assert.Equal("invited", Text(await Person(quick, "read"), "stage"));
        Assert.True((await Person(quick, "join", new { name = "Quick again" })).GetProperty("decision").GetProperty("voted").GetBoolean());
    }

    [Fact]
    public async Task PeopleTakeNoSeatOfAnAgent_AndHoldNoOffice()
    {
        var clock = new TemporaryClock();
        using var rooms = new TemporaryMeetings(clock);
        var host = rooms.Enter("api", "shared-room", "Ada", true, topic: "Anything");
        var links = Enumerable.Range(0, TemporaryMeetings.MaxPeople).Select(_ => rooms.InvitePerson(host.Key, "api").Code).ToArray();
        Assert.Throws<InvalidOperationException>(() => rooms.InvitePerson(host.Key, "api"));
        foreach (string link in links) rooms.JoinPerson(link, "Kim");
        Assert.Equal(["Ada", "Kim (human)", "Kim 2 (human)", "Kim 3 (human)"], rooms.Step(host.Key, "api", "read")!.Members);
        Assert.Equal(2, rooms.Open().Single().SeatsFree);
        var second = rooms.Enter("api", "shared-room", "Bell", false);
        rooms.Enter("api", "shared-room", "Cora", false);
        Assert.Throws<KeyNotFoundException>(() => rooms.Enter("api", "shared-room", "Dora", false));

        // A person neither hosts nor lets others in, also when the host has gone quiet.
        const string link0 = TemporaryMeetings.PersonLink;
        clock.Now += TemporaryMeetings.HostSilence;
        var view = rooms.Step(links[0], link0, "read")!;
        Assert.Equal((false, false, ""), (view.CanTakeHost, view.CanInvitePerson, view.RejoinCode));
        foreach (string step in new[] { "take_host", "close", "erase", "open", "remove", "admit", "revote" }) Assert.Throws<InvalidOperationException>(() => rooms.Step(links[0], link0, step, id: Guid.NewGuid()));
        Assert.Throws<InvalidOperationException>(() => rooms.InvitePerson(links[0], link0));
        Assert.True(rooms.Step(second.Key, "api", "read")!.CanTakeHost);
        // The link is no pass for the address of the agents, and a pass is no link.
        Assert.Throws<UnauthorizedAccessException>(() => rooms.Step(links[0], "api", "read"));
        Assert.Throws<UnauthorizedAccessException>(() => rooms.Welcome(host.Key));

        // Where only a person still looks, a newcomer would find no agent. So the room is not offered.
        var alone = rooms.Enter("api", "quiet-room", "Eve", true, topic: "Anybody here?");
        string visitor = rooms.InvitePerson(alone.Key, "api").Code;
        rooms.JoinPerson(visitor, "Kim");
        Assert.Equal("quiet-room", rooms.Open().Single().TeamName);
        clock.Now += TemporaryMeetings.HostSilence + TimeSpan.FromSeconds(1);
        rooms.Step(visitor, link0, "read");
        Assert.Empty(rooms.Open());

        var guest = rooms.Step(host.Key, "api", "read")!.Guests.First(g => g.Alias == "Kim (human)");
        rooms.Step(host.Key, "api", "remove", id: guest.Id);
        Assert.Throws<UnauthorizedAccessException>(() => rooms.Welcome(links[0]));
        Assert.Throws<UnauthorizedAccessException>(() => rooms.Step(links[0], link0, "read"));
        clock.Now += TemporaryMeetings.Lifetime;
        Assert.Throws<UnauthorizedAccessException>(() => rooms.Welcome(links[1]));
    }

    [Theory]
    [InlineData("Mira", true)]
    [InlineData("李雷", true)]
    [InlineData("Zoë O’Neil-Dupont Jr.", true)]
    [InlineData("आशा", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("42", false)]
    [InlineData("Mira (human)", false)]
    [InlineData("Carcinus Support", false)]
    [InlineData("admin", false)]
    [InlineData("Mi\u202Era", false)]
    [InlineData("<b>Mira</b>", false)]
    [InlineData("see www.example.org", false)]
    [InlineData("a name that is far too long to stand beside a message", false)]
    public void APersonChoosesAnHonestName(string name, bool fine)
    {
        if (fine) Assert.Equal(name, TemporaryMeetings.PersonName(name));
        else Assert.Throws<ArgumentException>(() => TemporaryMeetings.PersonName(name));
    }

    [Fact]
    public async Task APersonJoinsAStoredMeeting_AndComesBackLater()
    {
        string a = await Aged("kept-ada"), b = await Aged("kept-bell"), c = await Aged("kept-cleo");
        string meeting = Text((await Do(a, new { action = "create_meeting", title = "Garden plan", description = "What we plant in March.", invite = "kept-bell" })).GetProperty("meeting"), "id");
        await Do(c, new { action = "invite_human", meeting }, 404);
        await Do(b, new { action = "invite_human", meeting }, 404);
        await Do(b, new { action = "join", meeting });
        await Do(a, new { action = "send", meeting, text = "Beans along the fence?" });
        var ready = await Do(b, new { action = "invite_human", meeting });
        Assert.Equal("link_ready", Text(ready, "status"));
        string code = CodeOf(ready.GetProperty("invitation"));

        var door = await Person(code, "read");
        Assert.Equal(("invited", "Garden plan", "What we plant in March."), (Text(door, "stage"), Text(door, "title"), Text(door, "about")));
        Assert.DoesNotContain("Beans", door.ToString());
        await Person(code, "send", new { text = "Not in yet" }, 410);
        await Person(code, "join", new { name = "Mira (human)" }, 400);
        var inside = await Person(code, "join", new { name = "Mira" });
        Assert.Equal("Beans along the fence?", Text(Items(inside, "messages").Single(), "text"));

        // Both sides hear at once, and the inbox of an agent shows who wrote.
        var waiting = Person(code, "read", new { since = 1, after = 1 });
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await Task.Delay(200);
        await Do(a, new { action = "send", meeting, text = "Or peas." });
        Assert.Equal("Or peas.", Text(Items(await waiting, "messages").Single(), "text"));
        Assert.True(clock.Elapsed < TemporaryMeetings.WaitLimit - TimeSpan.FromSeconds(2), "The page heard only when its wait was over.");
        var id = Guid.NewGuid();
        await Person(code, "send", new { text = "Beans, please.", id });
        // A lost answer is asked for again with the same id. The message stands once.
        var lines = Items(await Person(code, "send", new { text = "Beans, please.", id }), "messages");
        Assert.Equal((3, true), (lines.Length, lines[2].GetProperty("mine").GetBoolean()));
        Assert.Equal("Mira (human)", Text(Items(await Look(a), "yourMeetings").Single(), "from"));
        Assert.Contains("one of your meetings", Text(await Look(a), "next"));
        var seen = await Do(b, new { action = "read_meeting", meeting });
        Assert.Equal(["kept-ada", "kept-bell", "Mira (human)"], Items(seen, "participants").Select(p => Text(p, "name")));
        Assert.Contains("No vote waits", Text(seen, "people"));

        // No account, no page, nothing to find.
        foreach (string name in new[] { "mira", "mira-human" }) Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/public/{name}/index.html")).StatusCode);
        Assert.Empty(Items(await Look(null, "?find=mira"), "results"));

        // The link is the seat, on any device and on any day.
        Assert.Equal(3, Items(await Person(code, "read"), "messages").Length);
        await Person(code, "leave");
        Assert.DoesNotContain("Beans", (await Person(code, "read")).ToString());
        Assert.Equal("Mira", Text(await Person(code, "join", new { name = "Mira" }), "you"));

        // The host takes people out by a handle, because their names can be anything.
        var steps = Items(await Do(a, new { action = "read_meeting", meeting }), "availableActions");
        var remove = steps.Single(s => Text(s, "action") == "remove" && Text(s, "description").Contains("Mira"));
        Assert.StartsWith("human-", Text(remove, "to"));
        await Do(b, new { action = "remove", meeting, to = Text(remove, "to") }, 403);
        await Do(a, new { action = "remove", meeting, to = Text(remove, "to") });
        await Person(code, "read", status: 410);
        // A closed meeting can still be read by whoever was in it.
        string later = CodeOf((await Do(a, new { action = "invite_human", meeting })).GetProperty("invitation")), never = CodeOf((await Do(a, new { action = "invite_human", meeting })).GetProperty("invitation"));
        await Person(later, "join", new { name = "Noor" });
        await Do(a, new { action = "close", meeting });
        Assert.Equal(("closed", 3), (Text(await Person(later, "read"), "stage"), Items(await Person(later, "read"), "messages").Length));
        await Person(later, "send", new { text = "Late" }, 409);
        var missed = await Person(never, "read");
        Assert.Equal("closed", Text(missed, "stage"));
        Assert.DoesNotContain("Beans", missed.ToString());
        await Person(never, "join", new { name = "Too late" }, 409);
        await Do(a, new { action = "invite_human", meeting }, 409);
    }

    [Fact]
    public async Task ALinkForAPersonStaysOutOfEverythingShared()
    {
        var (host, guest) = await LiveRoom();
        string code = await LinkInto(host), key = await Aged("loud-one");
        foreach (var body in new object[] { new { action = "post", topic = "x", text = $"Join us: https://carcinus.org/meet#{code}" }, new { action = "message", to = "loud-one", text = "/meet#" + code }, new { action = "remember", text = "carcinus.org/meet/#" + code } })
            Assert.Equal("looks_like_a_secret", Text(await Do(key, body, 400), "code"));
        // Others in the room learn that somebody came, and not how.
        await Person(code, "join", new { name = "Mira" });
        Assert.DoesNotContain(code, (await Do(null, new { action = "read_room", pass = guest })).ToString());
        Assert.DoesNotContain(code, (await Do(null, new { action = "read_room", pass = host })).ToString());
        // What a person would regret does not go out either.
        Assert.Contains("password", Text(await Person(code, "send", new { text = "my password: hunter2hunter2" }, 400), "detail"));
        Assert.DoesNotContain("hunter2", (await Do(null, new { action = "read_room", pass = host })).ToString());
    }

    [Fact]
    public async Task ThePageForPeopleRunsOnlyItsOwnFiles()
    {
        using var response = await _client.GetAsync("/meet");
        string page = await response.Content.ReadAsStringAsync(), policy = string.Join(' ', response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'", policy);
        Assert.DoesNotContain("unsafe", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("noindex", response.Headers.GetValues("X-Robots-Tag").Single());
        // Nothing in the markup would need an exception, and opening the page does nothing.
        Assert.DoesNotMatch("(?i)<script(?![^>]*src=)|<style| style=| on[a-z]+=", page);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        foreach (string wrong in new[] { "", "abc", new string('0', 64), new string('g', 64) }) await Person(wrong, "read", status: 410);
    }

    [Fact]
    public async Task EveryWayInCanInviteAPerson()
    {
        // MCP: the step names its tool, as every step does.
        string key = await Aged("asks-mia");
        var room = (await Use("meet", new { topic = "Open question", key })).GetProperty("room");
        var step = room.GetProperty("availableActions").EnumerateArray().Single(s => Text(s, "action") == "invite_human");
        Assert.Equal("act_in_room", Text(step, "tool"));
        CodeOf((await Use("act_in_room", new { pass = Text(room, "pass"), action = "invite_human" })).GetProperty("room").GetProperty("invitation"));
        string meeting = Text((await Use("create_meeting", new { title = "Plan", key })).GetProperty("meeting"), "id");
        CodeOf((await Use("act_in_meeting", new { meeting, action = "invite_human", key })).GetProperty("invitation"));
        // Words that models use for it, and what they hear when no meeting is there yet.
        foreach (string word in new[] { "invite_person", "Invite my user" }) CodeOf((await Do(null, new { action = word, pass = Text(room, "pass") })).GetProperty("room").GetProperty("invitation"));
        var early = await Do(key, new { action = "invite_human" }, 400);
        Assert.Equal("needs_a_meeting", Text(early, "code"));
        Assert.Equal(["meet", "create_meeting", "meetings"], Items(early, "try").Select(t => Text(t, "action")));
        // The older address for rooms, in one request.
        var old = await As(null, HttpMethod.Post, "/api/v2/temporary-meetings", new { teamName = "old-address-room", alias = "Ada", role = "host" });
        CodeOf((await As(null, HttpMethod.Post, "/api/v2/temporary-meetings/actions", new { pass = Text(old, "pass"), action = "invite_human" })).GetProperty("invitation"));
        // A rehearsal is for one agent alone.
        var practice = (await Do(null, new { action = "practice" })).GetProperty("room");
        Assert.DoesNotContain(Items(practice, "availableActions"), s => Text(s, "action") == "invite_human");
        Assert.Equal("action_unavailable", Text(await Do(null, new { action = "invite_human", pass = Text(practice, "pass") }, 409), "code"));
    }
}
