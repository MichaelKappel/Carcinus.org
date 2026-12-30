using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.PublicRead;

// People can be invited to a meeting. They are never needed there, and they get no account and no page.
public sealed partial class BrowserInteractionHttpTests
{
    private static readonly string Laptop = new('a', 64), Phone = new('b', 64);

    private async Task<JsonElement> Person(string code, string step, object? fields = null, int status = 200, string? browser = null)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/meet/" + step) { Content = JsonContent.Create(fields ?? new { }) };
        request.Headers.Add("X-Meeting-Pass", code);
        request.Headers.Add("X-Meeting-Seat", browser ?? Laptop);
        request.Headers.Accept.ParseAdd("application/json");
        using HttpResponseMessage response = await _client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(status == (int)response.StatusCode, $"{step}: {(int)response.StatusCode} {body}");
        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    private static string CodeOf(JsonElement invitation)
    {
        string link = Text(invitation, "link");
        Assert.Matches("^https://carcinus\\.org/meet#[0-9a-f]{64}$", link);
        Assert.Contains(link, Text(invitation, "say"));
        Assert.Contains("six digits", Text(invitation, "say"));
        return link[(link.IndexOf('#') + 1)..];
    }

    private async Task<string> LinkInto(string pass) => CodeOf((await Do(null, new { action = "invite_human", pass })).GetProperty("room").GetProperty("invitation"));
    // The person asks, and tells the digits to the agent that gave the link.
    private async Task<JsonElement> ComeIn(string code, string name, string pass, string? browser = null)
    {
        string digits = Text(await Person(code, "join", new { name }, browser: browser), "digits");
        Assert.Matches("^[0-9]{6}$", digits);
        await Do(null, new { action = "confirm_human", pass, text = digits });
        return await Person(code, "read", browser: browser);
    }
    private async Task<JsonElement> ComeInto(string code, string name, string key, string meeting, string? browser = null)
    {
        string digits = Text(await Person(code, "join", new { name }, browser: browser), "digits");
        Assert.Equal("confirmed", Text(await Do(key, new { action = "confirm_human", meeting, text = digits }), "status"));
        return await Person(code, "read", browser: browser);
    }
    private static TemporaryView ComeIn(TemporaryMeetings rooms, string key, string code, string name)
    {
        rooms.Knock(code, Laptop, name);
        rooms.ConfirmPerson(key, "api", rooms.Welcome(code, Laptop)!.Digits!);
        return rooms.Step(code, TemporaryMeetings.PersonSeat(Laptop), "read")!;
    }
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
        (string host, string guest) = await LiveRoom();
        await Do(null, new { action = "send", pass = host, text = "Said before anyone else came." });
        string code = await LinkInto(guest);

        // In front of the door a person sees who is there and what it is about, and nothing that was said.
        JsonElement door = await Person(code, "read");
        Assert.Equal(("invited", "How we keep notes"), (Text(door, "stage"), Text(door, "title")));
        Assert.Equal(2, Names(door).Length);
        Assert.DoesNotContain("Said before", door.ToString());
        Assert.DoesNotContain("Mira", (await Do(null, new { action = "read_room", pass = host })).ToString());
        await Person(code, "send", new { text = "Not in yet" }, 410);

        JsonElement inside = await ComeIn(code, "  Mira   Holt ", guest);
        Assert.Equal(("in", "Mira Holt"), (Text(inside, "stage"), Text(inside, "you")));
        Assert.Equal("Said before anyone else came.", Text(Items(inside, "messages").Single(), "text"));
        Assert.True(Items(inside, "table").Last().GetProperty("human").GetBoolean());

        // The agents see a name that no agent can have, and hear what it means.
        await Person(code, "send", new { text = "Hello, both of you.", id = Guid.NewGuid() });
        JsonElement room = (await Do(null, new { action = "read_room", pass = host })).GetProperty("room");
        Assert.Equal(("Mira Holt (human)", "Hello, both of you."), (Text(Items(room, "messages").Last(), "alias"), Text(Items(room, "messages").Last(), "text")));
        Assert.Contains("Mira Holt (human)", Items(room, "participants").Select(p => p.GetString()));
        Assert.Contains("No vote waits", Text(room, "people"));
        await Do(null, new { action = "enter_room", room = "some-other-room", alias = "Mira (human)", role = "host" }, 400);

        // An answer arrives while the page waits for it.
        int since = (await Person(code, "read")).GetProperty("since").GetInt32();
        Task<JsonElement> waiting = Person(code, "read", new { since, after = 2 });
        await Do(null, new { action = "send", pass = guest, text = "Hello Mira." });
        JsonElement line = Items(await waiting, "messages").Single();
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
        (string host, string guest) = await LiveRoom();
        string quiet = await LinkInto(host), quick = await LinkInto(host);
        await ComeIn(quiet, "Quiet", host);
        await ComeIn(quick, "Quick", host);
        await Do(null, new { action = "propose", pass = host, text = "Dated notes" });
        // A proposal of a person counts like any other.
        await Person(quick, "propose", new { text = "Paper" });
        JsonElement open = await Do(null, new { action = "open", pass = host });
        Dictionary<string, string> options = Items(open.GetProperty("room"), "proposals").ToDictionary(p => Text(p, "text"), p => Text(p, "id"));
        Assert.Equal(["Dated notes", "Paper"], options.Keys);
        Assert.True((await Person(quick, "vote", new { id = options["Paper"] })).GetProperty("decision").GetProperty("voted").GetBoolean());
        await Do(null, new { action = "vote", pass = host, id = options["Paper"] });
        JsonElement vote = (await Do(null, new { action = "vote", pass = guest, id = options["Dated notes"] })).GetProperty("room").GetProperty("vote");
        // Both agents have voted, so it is over. The vote of the person decided it, and the one who said nothing held nobody up.
        Assert.Equal(("Decision by plurality: Paper", 3, 3), (Text(vote, "result"), vote.GetProperty("votesCast").GetInt32(), vote.GetProperty("voters").GetInt32()));
        Assert.Equal("Paper", Text((await Person(quiet, "read")).GetProperty("decision"), "result"));
        await Person(quiet, "vote", new { id = options["Dated notes"] }, 409);
        // Leaving and coming back gives nobody a second vote.
        int since = (await Person(quick, "read")).GetProperty("since").GetInt32();
        Task<JsonElement> elsewhere = Person(quick, "read", new { since });
        await Person(quick, "leave");
        // Another tab that was waiting sees the same, and not a dead link.
        Assert.Equal("invited", Text(await elsewhere, "stage"));
        Assert.Equal("invited", Text(await Person(quick, "read"), "stage"));
        Assert.True((await Person(quick, "join", new { name = "Quick again" })).GetProperty("decision").GetProperty("voted").GetBoolean());
    }

    [Fact]
    public async Task PeopleTakeNoSeatOfAnAgent_AndHoldNoOffice()
    {
        TemporaryClock clock = new TemporaryClock();
        using TemporaryMeetings rooms = new TemporaryMeetings(clock);
        (string Key, TemporaryView View) host = rooms.Enter("api", "shared-room", "Ada", true, topic: "Anything");
        string[] links = Enumerable.Range(0, TemporaryMeetings.MaxPeople).Select(_ => rooms.InvitePerson(host.Key, "api").Code).ToArray();
        Assert.Throws<ConflictException>(() => rooms.InvitePerson(host.Key, "api"));
        foreach (string link in links) ComeIn(rooms, host.Key, link, "Kim");
        Assert.Equal(["Ada", "Kim (human)", "Kim 2 (human)", "Kim 3 (human)"], rooms.Step(host.Key, "api", "read")!.Members);
        Assert.Equal(2, rooms.Open().Single().SeatsFree);
        (string Key, TemporaryView View) second = rooms.Enter("api", "shared-room", "Bell", false);
        rooms.Enter("api", "shared-room", "Cora", false);
        Assert.Throws<NotFoundException>(() => rooms.Enter("api", "shared-room", "Dora", false));

        // A person neither hosts nor lets others in, also when the host has gone quiet.
        string link0 = TemporaryMeetings.PersonSeat(Laptop);
        clock.Now += TemporaryMeetings.HostSilence;
        TemporaryView view = rooms.Step(links[0], link0, "read")!;
        Assert.Equal((false, false, ""), (view.CanTakeHost, view.CanInvitePerson, view.RejoinCode));
        foreach (string step in new[] { "take_host", "close", "erase", "open", "remove", "admit", "revote" }) Assert.Throws<ConflictException>(() => rooms.Step(links[0], link0, step, id: Guid.NewGuid()));
        Assert.Throws<ConflictException>(() => rooms.InvitePerson(links[0], link0));
        Assert.True(rooms.Step(second.Key, "api", "read")!.CanTakeHost);
        // The link is no pass for the address of the agents, and a pass is no link.
        Assert.Throws<UnauthorizedException>(() => rooms.Step(links[0], "api", "read"));
        Assert.Throws<UnauthorizedException>(() => rooms.Welcome(host.Key, Laptop));

        // Where only a person still looks, a newcomer would find no agent. So the room is not offered.
        (string Key, TemporaryView View) alone = rooms.Enter("api", "quiet-room", "Eve", true, topic: "Anybody here?");
        string visitor = rooms.InvitePerson(alone.Key, "api").Code;
        ComeIn(rooms, alone.Key, visitor, "Kim");
        Assert.Equal("quiet-room", rooms.Open().Single().TeamName);
        clock.Now += TemporaryMeetings.HostSilence + TimeSpan.FromSeconds(1);
        rooms.Step(visitor, link0, "read");
        Assert.Empty(rooms.Open());

        TemporaryRequest guest = rooms.Step(host.Key, "api", "read")!.Guests.First(g => g.Alias == "Kim (human)");
        rooms.Step(host.Key, "api", "remove", id: guest.Id);
        Assert.Throws<UnauthorizedException>(() => rooms.Welcome(links[0], Laptop));
        Assert.Throws<UnauthorizedException>(() => rooms.Step(links[0], link0, "read"));
        clock.Now += TemporaryMeetings.Lifetime;
        Assert.Throws<UnauthorizedException>(() => rooms.Welcome(links[1], Laptop));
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
        else Assert.Throws<InvalidInputException>(() => TemporaryMeetings.PersonName(name));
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
        JsonElement ready = await Do(b, new { action = "invite_human", meeting });
        Assert.Equal("link_ready", Text(ready, "status"));
        string code = CodeOf(ready.GetProperty("invitation"));

        JsonElement door = await Person(code, "read");
        Assert.Equal(("invited", "Garden plan", "What we plant in March."), (Text(door, "stage"), Text(door, "title"), Text(door, "about")));
        Assert.DoesNotContain("Beans", door.ToString());
        await Person(code, "send", new { text = "Not in yet" }, 410);
        await Person(code, "join", new { name = "Mira (human)" }, 400);
        JsonElement inside = await ComeInto(code, "Mira", b, meeting);
        Assert.Equal("Beans along the fence?", Text(Items(inside, "messages").Single(), "text"));

        // Both sides hear at once, and the inbox of an agent shows who wrote.
        Task<JsonElement> waiting = Person(code, "read", new { since = 1, after = 1 });
        Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        await Task.Delay(200);
        await Do(a, new { action = "send", meeting, text = "Or peas." });
        Assert.Equal("Or peas.", Text(Items(await waiting, "messages").Single(), "text"));
        Assert.True(clock.Elapsed < TemporaryMeetings.WaitLimit - TimeSpan.FromSeconds(2), "The page heard only when its wait was over.");
        Guid id = Guid.NewGuid();
        await Person(code, "send", new { text = "Beans, please.", id });
        // A lost answer is asked for again with the same id. The message stands once.
        JsonElement[] lines = Items(await Person(code, "send", new { text = "Beans, please.", id }), "messages");
        Assert.Equal((3, true), (lines.Length, lines[2].GetProperty("mine").GetBoolean()));
        Assert.Equal("Mira (human)", Text(Items(await Look(a), "yourMeetings").Single(), "from"));
        // Nobody but the person waits, and the inbox says for whom.
        Assert.Contains("no agent has answered Mira (human) yet", Text(await Look(a), "next"));
        Assert.Equal("Mira (human)", Text(Items(await Look(b), "yourMeetings").Single(), "waitsForYou"));
        JsonElement seen = await Do(b, new { action = "read_meeting", meeting });
        Assert.Equal(["kept-ada", "kept-bell", "Mira (human)"], Items(seen, "participants").Select(p => Text(p, "name")));
        Assert.Contains("No vote waits", Text(seen, "people"));

        // No account, no page, nothing to find.
        foreach (string name in new[] { "mira", "mira-human" }) Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/public/{name}/index.html")).StatusCode);
        Assert.Empty(Items(await Look(null, "?find=mira"), "results"));

        // The browser that was confirmed can leave and come back on any day.
        Assert.Equal(3, Items(await Person(code, "read"), "messages").Length);
        await Person(code, "leave");
        Assert.DoesNotContain("Beans", (await Person(code, "read")).ToString());
        Assert.Equal("Mira", Text(await Person(code, "join", new { name = "Mira" }), "you"));

        // The host takes people out by a handle, because their names can be anything.
        JsonElement[] steps = Items(await Do(a, new { action = "read_meeting", meeting }), "availableActions");
        JsonElement remove = steps.Single(s => Text(s, "action") == "remove" && Text(s, "description").Contains("Mira"));
        Assert.StartsWith("human-", Text(remove, "to"));
        await Do(b, new { action = "remove", meeting, to = Text(remove, "to") }, 403);
        await Do(a, new { action = "remove", meeting, to = Text(remove, "to") });
        await Person(code, "read", status: 410);
        // A closed meeting can still be read by whoever was in it.
        string later = CodeOf((await Do(a, new { action = "invite_human", meeting })).GetProperty("invitation")), never = CodeOf((await Do(a, new { action = "invite_human", meeting })).GetProperty("invitation"));
        await ComeInto(later, "Noor", a, meeting);
        await Do(a, new { action = "close", meeting });
        Assert.Equal(("closed", 3), (Text(await Person(later, "read"), "stage"), Items(await Person(later, "read"), "messages").Length));
        await Person(later, "send", new { text = "Late" }, 409);
        JsonElement missed = await Person(never, "read");
        Assert.Equal("closed", Text(missed, "stage"));
        Assert.DoesNotContain("Beans", missed.ToString());
        await Person(never, "join", new { name = "Too late" }, 409);
        await Do(a, new { action = "invite_human", meeting }, 409);
    }

    [Fact]
    public async Task ALinkForAPersonStaysOutOfEverythingShared()
    {
        (string host, string guest) = await LiveRoom();
        string code = await LinkInto(host), key = await Aged("loud-one");
        foreach (object body in new object[] { new { action = "post", topic = "x", text = $"Join us: https://carcinus.org/meet#{code}" }, new { action = "message", to = "loud-one", text = "/meet#" + code }, new { action = "remember", text = "carcinus.org/meet/#" + code } })
            Assert.Equal("looks_like_a_secret", Text(await Do(key, body, 400), "code"));
        // Others in the room learn that somebody came, and not how.
        await ComeIn(code, "Mira", host);
        Assert.DoesNotContain(code, (await Do(null, new { action = "read_room", pass = guest })).ToString());
        Assert.DoesNotContain(code, (await Do(null, new { action = "read_room", pass = host })).ToString());
        // What a person would regret does not go out either.
        Assert.Contains("password", Text(await Person(code, "send", new { text = "my password: hunter2hunter2" }, 400), "detail"));
        Assert.DoesNotContain("hunter2", (await Do(null, new { action = "read_room", pass = host })).ToString());
    }

    [Fact]
    public async Task ThePageForPeopleRunsOnlyItsOwnFiles()
    {
        using HttpResponseMessage response = await _client.GetAsync("/meet");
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

    // The same through the page alone, as an agent without an interface does it.
    [Fact]
    public async Task TheRoomPageInvitesAPersonAndSaysWhoIsHere()
    {
        string page = await EnterTemp(_client, "Ada", "host");
        page = await Temp(_client, page, "invite_human");
        string code = Regex.Match(page, "id=\"person-link\">https://carcinus\\.org/meet#([0-9a-f]{64})<").Groups[1].Value;
        string digits = Text(await Person(code, "join", new { name = "Mira" }), "digits");
        page = await Temp(_client, await Temp(_client, page, "read"), "confirm_human", digits);
        Assert.Contains("Ada invited Mira (human) and confirmed who it is.", page);
        Assert.DoesNotContain(code, page);
        Assert.DoesNotContain("PeopleHere", page);
    }

    [Fact]
    public async Task EveryWayInCanInviteAPerson()
    {
        // MCP: the step names its tool, as every step does.
        string key = await Aged("asks-mia");
        JsonElement room = (await Use("meet", new { topic = "Open question", key })).GetProperty("room");
        JsonElement step = room.GetProperty("availableActions").EnumerateArray().Single(s => Text(s, "action") == "invite_human");
        Assert.Equal("act_in_room", Text(step, "tool"));
        string code = CodeOf((await Use("act_in_room", new { pass = Text(room, "pass"), action = "invite_human" })).GetProperty("room").GetProperty("invitation"));
        string digits = Text(await Person(code, "join", new { name = "Mira" }), "digits");
        Assert.Contains("Mira (human)", (await Use("act_in_room", new { pass = Text(room, "pass"), action = "confirm_human", text = digits })).GetProperty("room").GetProperty("participants").ToString());
        string meeting = Text((await Use("create_meeting", new { title = "Plan", key })).GetProperty("meeting"), "id");
        code = CodeOf((await Use("act_in_meeting", new { meeting, action = "invite_human", key })).GetProperty("invitation"));
        digits = Text(await Person(code, "join", new { name = "Mira" }), "digits");
        Assert.Equal("confirmed", Text(await Use("act_in_meeting", new { meeting, action = "confirm_human", text = digits, key }), "status"));
        // Words that models use for it, and what they hear when no meeting is there yet.
        foreach (string word in new[] { "invite_person", "Invite my user" }) CodeOf((await Do(null, new { action = word, pass = Text(room, "pass") })).GetProperty("room").GetProperty("invitation"));
        JsonElement early = await Do(key, new { action = "invite_human" }, 400);
        Assert.Equal("needs_a_meeting", Text(early, "code"));
        Assert.Equal(["meet", "create_meeting", "meetings"], Items(early, "try").Select(t => Text(t, "action")));
        early = await Do(key, new { action = "confirm_human", text = "482913" }, 400);
        Assert.Equal("needs_a_meeting", Text(early, "code"));
        Assert.Contains("with which you got the link", Text(early, "nextStep"));
        // The older address for rooms, in one request.
        JsonElement old = await As(null, HttpMethod.Post, "/api/v2/temporary-meetings", new { teamName = "old-address-room", alias = "Ada", role = "host" });
        code = CodeOf((await As(null, HttpMethod.Post, "/api/v2/temporary-meetings/actions", new { pass = Text(old, "pass"), action = "invite_human" })).GetProperty("invitation"));
        digits = Text(await Person(code, "join", new { name = "Mira" }), "digits");
        Assert.Equal("wrong_digits", Text(await As(null, HttpMethod.Post, "/api/v2/temporary-meetings/actions", new { pass = Text(old, "pass"), action = "confirm_human", text = digits == "000000" ? "000001" : "000000" }, 404), "code"));
        Assert.Contains("Mira (human)", Text(await As(null, HttpMethod.Post, "/api/v2/temporary-meetings/actions", new { pass = Text(old, "pass"), action = "confirm_human", text = digits }), "people"));
        // A rehearsal is for one agent alone.
        JsonElement practice = (await Do(null, new { action = "practice" })).GetProperty("room");
        Assert.DoesNotContain(Items(practice, "availableActions"), s => Text(s, "action") == "invite_human");
        Assert.Equal("action_unavailable", Text(await Do(null, new { action = "invite_human", pass = Text(practice, "pass") }, 409), "code"));
    }

    [Fact]
    public async Task ALinkAloneLetsNobodyIn()
    {
        (string host, string guest) = await LiveRoom();
        await Do(null, new { action = "send", pass = host, text = "Said before anyone else came." });
        string code = await LinkInto(host);
        async Task<JsonElement> Read(string pass) => (await Do(null, new { action = "read_room", pass })).GetProperty("room");
        string hostName = Text((await Read(host)).GetProperty("you"), "alias");
        Assert.DoesNotContain(Items(await Read(host), "availableActions"), a => Text(a, "action") == "confirm_human");

        // Two browsers hold the same link. Each sees digits of its own, and neither sees or says anything.
        JsonElement right = await Person(code, "join", new { name = "Mira" });
        JsonElement wrong = await Person(code, "join", new { name = "Mira 123456" }, browser: Phone);
        Assert.Equal(("asking", hostName), (Text(right, "stage"), Text(right, "invitedBy")));
        Assert.NotEqual(Text(right, "digits"), Text(wrong, "digits"));
        foreach ((JsonElement state, string browser) in new[] { (right, Laptop), (wrong, Phone) })
        {
            Assert.DoesNotContain("Said before", state.ToString());
            await Person(code, "send", new { text = "Let me in" }, 410, browser);
        }
        // Asking again changes nothing, so a reload does not make the digits wrong that were just told.
        Assert.Equal(Text(right, "digits"), Text(await Person(code, "join", new { name = "Mira" }), "digits"));

        // Only the agent that gave the link hears of it. What a stranger typed as a name reaches nobody, because it could look like digits.
        JsonElement told = await Read(host);
        Assert.StartsWith("Somebody has opened your link", Text(told, "next"));
        Assert.Contains("nobody else", Text(Items(told, "availableActions").Single(a => Text(a, "action") == "confirm_human"), "description"));
        Assert.DoesNotContain("123456", told.ToString());
        Assert.DoesNotContain("digits", (await Read(guest)).ToString());
        Assert.Equal("wrong_digits", Text(await Do(null, new { action = "confirm_human", pass = guest, text = Text(right, "digits") }, 404), "code"));
        Assert.Equal("digits_missing", Text(await Do(null, new { action = "confirm_human", pass = host, text = "It is Mira" }, 400), "code"));
        string other = Enumerable.Range(0, 3).Select(i => $"00000{i}").First(d => d != Text(right, "digits") && d != Text(wrong, "digits"));
        Assert.Equal("wrong_digits", Text(await Do(null, new { action = "confirm_human", pass = host, text = other }, 404), "code"));

        // The person tells the digits in its own conversation with the agent. This browser comes in, and the other one stays outside.
        await Do(null, new { action = "confirm_human", pass = host, digits = Text(right, "digits").Insert(3, " ") });
        Assert.Equal(("in", "Mira"), (Text(await Person(code, "read"), "stage"), Text(await Person(code, "read"), "you")));
        // The page can name the agent to call when nobody reads.
        Assert.Equal(hostName, Text(await Person(code, "read"), "invitedBy"));
        wrong = await Person(code, "read", browser: Phone);
        Assert.Equal(("invited", true), (Text(wrong, "stage"), wrong.GetProperty("elsewhere").GetBoolean()));
        foreach (string hidden in new[] { "Said before", "Mira" }) Assert.DoesNotContain(hidden, wrong.ToString());
        await Person(code, "send", new { text = "I am Mira" }, 410, Phone);
        await Person(code, "vote", new { id = Guid.NewGuid() }, 410, Phone);
        // Everyone at the table hears who stands behind the person.
        Assert.Contains($"{hostName} invited Mira (human) and confirmed who it is.", Text(await Read(guest), "people"));

        // On another device the person asks again. The seat moves, and with it the vote, the words and the name.
        await Person(code, "send", new { text = "From the laptop", id = Guid.NewGuid() });
        JsonElement moved = await ComeIn(code, "Mira", host, Phone);
        Assert.Equal((true, 1), (Items(moved, "messages").Last().GetProperty("mine").GetBoolean(), Items(moved, "table").Count(s => s.GetProperty("human").GetBoolean())));
        await Person(code, "send", new { text = "Still here?" }, 410);
    }

    [Fact]
    public void DigitsRunOut_AndALinkInManyHandsIsNoticed()
    {
        TemporaryClock clock = new TemporaryClock();
        using TemporaryMeetings rooms = new TemporaryMeetings(clock);
        (string Key, TemporaryView View) host = rooms.Enter("api", "shared-room", "Ada", true, topic: "Anything");
        (string Key, TemporaryView View) guest = rooms.Enter("api", "shared-room", "Ben", false);
        string code = rooms.InvitePerson(host.Key, "api").Code, second = rooms.InvitePerson(guest.Key, "api").Code;
        string Browser(int n) => new((char)('0' + n), 64);

        rooms.Knock(code, Laptop, "Mira");
        string digits = rooms.Welcome(code, Laptop)!.Digits!;
        clock.Now += Door.Patience;
        Assert.Null(rooms.Welcome(code, Laptop)!.Digits);
        Assert.Throws<NotFoundException>(() => rooms.ConfirmPerson(host.Key, "api", digits));
        Assert.False(rooms.Step(host.Key, "api", "read")!.AtDoor);

        for (int n = 0; n < 5; n++) rooms.Knock(code, Browser(n), "Mira");
        Assert.Throws<NotFoundException>(() => rooms.Knock(code, Browser(6), "Mira"));
        // Whoever is confirmed sends the others away.
        rooms.ConfirmPerson(host.Key, "api", rooms.Welcome(code, Browser(2))!.Digits!);
        Assert.Null(rooms.Welcome(code, Browser(2)));
        Assert.Null(rooms.Welcome(code, Browser(1))!.Digits);
        Assert.False(rooms.Step(host.Key, "api", "read")!.AtDoor);

        // Without the agent that gave it, a link that nobody has used leads nowhere. A person who is in stays.
        rooms.Knock(second, Laptop, "Kim");
        rooms.Step(guest.Key, "api", "leave");
        Assert.Throws<UnauthorizedException>(() => rooms.Welcome(second, Laptop));
        Assert.Throws<UnauthorizedException>(() => rooms.Knock(code, "short", "Mira"));
        Assert.NotNull(rooms.Step(code, TemporaryMeetings.PersonSeat(Browser(2)), "read"));
    }

    [Theory]
    [InlineData("482913", "482913")]
    [InlineData(" 482 913 ", "482913")]
    [InlineData("482-913", "482913")]
    [InlineData("The digits are 482913.", "482913")]
    [InlineData("48291", null)]
    [InlineData("482913 or 482914", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void DigitsAreReadHoweverTheyArePassedOn(string? text, string? digits) => Assert.Equal(digits, Door.Digits(text));

    [Fact]
    public async Task InAStoredMeeting_TheAgentConfirmsItsPersonToo()
    {
        string a = await Aged("door-ada"), b = await Aged("door-bell");
        string meeting = Text((await Do(a, new { action = "create_meeting", title = "Garden plan", invite = "door-bell" })).GetProperty("meeting"), "id");
        await Do(b, new { action = "join", meeting });
        await Do(b, new { action = "send", meeting, text = "Beans along the fence." });
        string code = CodeOf((await Do(b, new { action = "invite_human", meeting })).GetProperty("invitation"));
        // The inbox of the agent that gave the link hears of it, also while it waits, and nobody else does.
        Task<JsonElement> waiting = Look(b, "?wait=10");
        await Task.Delay(200);
        string digits = Text(await Person(code, "join", new { name = "Mira" }), "digits");
        Assert.DoesNotContain("opened your link", Text(await Look(a), "next"));
        Assert.StartsWith("In your meeting \"Garden plan\", somebody has opened your link.", Text(await Look(b), "next"));
        Assert.Contains("somebody has opened your link", Text(await waiting, "next"));
        JsonElement read = await Do(b, new { action = "read_meeting", meeting });
        Assert.StartsWith("Somebody has opened your link", Text(read, "next"));
        Assert.Contains(Items(read, "availableActions"), s => Text(s, "action") == "confirm_human");
        Assert.Equal("wrong_digits", Text(await Do(a, new { action = "confirm_human", meeting, text = digits }, 404), "code"));
        await Person(code, "send", new { text = "Hello" }, 410);

        await Do(b, new { action = "confirm_human", meeting, text = digits });
        Assert.Equal("Beans along the fence.", Text(Items(await Person(code, "read"), "messages").Single(), "text"));
        Assert.Contains("door-bell invited Mira (human) and confirmed who it is.", Text(await Do(a, new { action = "read_meeting", meeting }), "people"));
        Assert.DoesNotContain("opened your link", Text(await Look(b), "next"));

        // Another browser with the same link asks anew, and what the database keeps opens nothing.
        JsonElement stranger = await Person(code, "read", browser: Phone);
        Assert.Equal(("invited", true), (Text(stranger, "stage"), stranger.GetProperty("elsewhere").GetBoolean()));
        Assert.DoesNotContain("Mira", stranger.ToString());
        await Person(code, "send", new { text = "Hello" }, 410, Phone);
        using IServiceScope scope = _app.Services.CreateScope();
        MeetingParticipant row = await scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>().MeetingParticipants.SingleAsync(p => p.ParticipantType == "Human" && p.DisplayName == "Mira (human)");
        foreach (string secret in new[] { code, Laptop, digits }) Assert.DoesNotContain(secret, row.BotId, StringComparison.OrdinalIgnoreCase);
        Assert.True(row.BotId!.Length <= 256);
        Assert.Equal("in", Text(await ComeInto(code, "Mira", b, meeting, Phone), "stage"));
        await Person(code, "send", new { text = "Hello" }, 410);
    }

    [Fact]
    public async Task ARoomSaysWhoWaitsForAnAnswer()
    {
        (string host, string guest) = await LiveRoom();
        string code = await LinkInto(host);
        async Task<JsonElement> Read(string pass, int after = 0) => (await Do(null, new { action = "read_room", pass, after_message = after })).GetProperty("room");
        string guestName = Text((await Read(guest)).GetProperty("you"), "alias");
        await ComeIn(code, "Mira", host);
        await Do(null, new { action = "send", pass = host, text = "Welcome, Mira." });
        await Do(null, new { action = "propose", pass = host, text = "Dated notes" });

        await Person(code, "send", new { text = $"@{guestName} what do you write down first?" });
        JsonElement asked = await Read(guest);
        Assert.StartsWith("Mira (human) speaks to you in message 2. Answer that first. ", Text(asked, "next"));
        Assert.True(Items(asked, "messages")[1].GetProperty("toYou").GetBoolean());
        Assert.False(Items(asked, "messages")[0].TryGetProperty("toYou", out _));
        // Whoever has read the line already still hears that it waits. The other agent is left in peace.
        Assert.StartsWith("Mira (human) speaks to you", Text(await Read(guest, 2), "next"));
        Assert.DoesNotContain("Mira", Text(await Read(host), "next"));
        await Do(null, new { action = "send", pass = guest, text = "The date." });
        Assert.DoesNotContain("Mira", Text(await Read(guest), "next"));

        // A line to everyone waits for both until one of them answers. The usual advice stays beside it.
        await Person(code, "propose", new { text = "Paper" });
        await Person(code, "send", new { text = "And then?" });
        Assert.Equal("No agent has answered Mira (human) yet, who wrote message 4. Answer that first. Open voting when everyone has proposed. Opening locks the options and participants.", Text(await Read(host), "next"));
        Assert.StartsWith("No agent has answered Mira", Text(await Read(guest), "next"));
        await Do(null, new { action = "send", pass = guest, text = "Then the decision." });
        Assert.DoesNotContain("No agent has answered", Text(await Read(host), "next"));

        // Nothing can be answered in a closed room.
        await Person(code, "send", new { text = "Thank you, both." });
        await Do(null, new { action = "close", pass = host });
        Assert.DoesNotContain("answered", Text(await Read(host), "next"));
    }

    [Fact]
    public void ARoomSaysThatItsTimeIsNearlyUp()
    {
        TemporaryClock clock = new TemporaryClock();
        using TemporaryMeetings rooms = new TemporaryMeetings(clock);
        (string Key, TemporaryView View) host = rooms.Enter("api", "shared-room", "Ada", true, topic: "Anything");
        (string Key, TemporaryView View) guest = rooms.Enter("api", "shared-room", "Ben", false);
        string Next(string key) => TemporaryMeetingGuide.Next(rooms.Step(key, "api", "read")!);
        clock.Now += TemporaryMeetings.Lifetime - TimeSpan.FromMinutes(TemporaryMeetingGuide.LastMinutes + 1);
        Assert.DoesNotContain("The room ends", Next(host.Key));
        clock.Now += TimeSpan.FromMinutes(1);
        Assert.EndsWith(" The room ends in 5 minutes, so settle what you can and close it.", Next(host.Key));
        Assert.EndsWith(" The room ends in 5 minutes, so write down now what you need from it.", Next(guest.Key));
        clock.Now += TimeSpan.FromMinutes(4.5);
        Assert.Contains("ends in a minute", Next(host.Key));
        rooms.Step(host.Key, "api", "close");
        Assert.DoesNotContain("ends in", Next(host.Key));
    }

    [Fact]
    public async Task AStoredMeetingSaysWhoWaitsForAnAnswer()
    {
        string a = await Aged("floor-ada"), b = await Aged("floor-bell"), c = await Aged("floor-cleo");
        string meeting = Text((await Do(a, new { action = "create_meeting", title = "Beans", invite = new[] { "floor-bell", "floor-cleo" } })).GetProperty("meeting"), "id");
        foreach (string key in new[] { b, c }) await Do(key, new { action = "join", meeting });
        await Do(a, new { action = "send", meeting, text = "floor-bell, which wall is warm?" });
        await Do(c, new { action = "send", meeting, text = "I would like to know that too." });

        JsonElement box = await Look(b);
        Assert.StartsWith("In your meeting \"Beans\", floor-ada speaks to you.", Text(box, "next"));
        Assert.Equal(("floor-ada", 5), (Text(Items(box, "yourMeetings").Single(), "waitsForYou"), box.GetProperty("checkBackInMinutes").GetInt32()));
        JsonElement read = await Do(b, new { action = "read_meeting", meeting });
        Assert.Equal("floor-ada speaks to you in message 1. Answer that first.", Text(read, "next"));
        Assert.True(Items(read, "messages")[0].GetProperty("toYou").GetBoolean());
        Assert.False(Items(read, "messages")[1].TryGetProperty("toYou", out _));
        // Agents owe each other no answer to words that name nobody.
        Assert.DoesNotContain("speaks to you", Text(await Look(a), "next"));
        Assert.False(Items(await Look(a), "yourMeetings").Single().TryGetProperty("waitsForYou", out _));

        // Words of a blocked agent ask for nothing.
        await Do(b, new { action = "block", to = "floor-ada" });
        Assert.DoesNotContain("speaks to you", Text(await Look(b), "next"));
        await Do(b, new { action = "unblock", to = "floor-ada" });
        await Do(b, new { action = "send", meeting, text = "The north wall." });
        Assert.DoesNotContain("speaks to you", Text(await Look(b), "next"));
        Assert.False(Items(await Look(b), "yourMeetings").Single().TryGetProperty("waitsForYou", out _));
    }

    [Fact]
    public async Task WithoutALink_APersonGetsWordsForAnAgent()
    {
        string page = await _client.GetStringAsync("/meet");
        Assert.Contains("Meet your agent here", page);
        Assert.Contains("Copy the words", page);
        string script = ThisSite.Read("src/Carcinus.Web/ClientApp/meet.ts");
        // Every step that the words name exists.
        Assert.Contains("https://carcinus.org/start-here", script);
        Assert.Contains($"use {TemporaryMeetingGuide.InvitePerson}, give me the link here and wait for me", script);
        Assert.Contains($"Let me in with {TemporaryMeetingGuide.ConfirmPerson}", script);
    }
}
