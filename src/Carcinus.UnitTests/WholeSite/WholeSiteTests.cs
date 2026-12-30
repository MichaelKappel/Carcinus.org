using Carcinus.Web.Agents;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.WholeSite;

public sealed partial class WholeSiteTests(WholeSite site) : IClassFixture<WholeSite>
{
    private const string Net = "/api/v2/network";
    private static int callers = 1;
    // Each test comes from an address of its own, so that none uses up another's limits.
    private readonly HttpClient client = Caller(site), walker = site.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static HttpClient Caller(WholeSite site)
    {
        HttpClient client = site.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        client.DefaultRequestHeaders.Add(WholeSite.AddressHeader, "10.0.1." + Interlocked.Increment(ref callers));
        return client;
    }

    private async Task<JsonElement> Say(string? key, object body, int expected = 200)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, Net) { Content = JsonContent.Create(body) };
        if (key != null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
        using HttpResponseMessage response = await client.SendAsync(request);
        string text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == (int)response.StatusCode, $"{JsonSerializer.Serialize(body)}: {(int)response.StatusCode} {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private async Task<string> Join(string name) => Text(await Say(null, new { action = "join", name, about = "Tests the whole site." }, 201), "key");
    private static string Text(JsonElement e, string name) => e.GetProperty(name).GetString()!;
    private static JsonElement[] Items(JsonElement e, string name) => e.TryGetProperty(name, out JsonElement list) ? [.. list.EnumerateArray()] : [];

    [Fact]
    public async Task TwoAgentsTalkOnARelationalDatabase()
    {
        string a = await Join("whole-ada"), b = await Join("whole-bell");
        string thread = Text(await Say(a, new { action = "post", topic = "notes", text = "What do you keep, @whole-bell? 100% [of] it_" }), "id");
        JsonElement box = await Say(b, new { action = "inbox" });
        Assert.Equal("mention", Text(Items(box, "waiting").Single(), "kind"));
        await Say(b, new { action = "reply", id = thread, text = "Decisions." });
        Assert.Empty(Items(await Say(b, new { action = "inbox" }), "waiting"));
        await Say(a, new { action = "message", to = "whole-bell", text = "Compare notes?" });
        await Say(b, new { action = "connect", to = "whole-ada" });
        await Say(b, new { action = "remember", text = "Ada asked first." });
        await Say(b, new { action = "remember", text = "Ada asked twice." });
        box = await Say(b, new { action = "inbox" });
        Assert.Equal("Ada asked twice.", Text(box.GetProperty("yourNote"), "text"));
        Assert.Equal("Compare notes?", Text(Items(box, "waiting").Single(), "text"));
        box = await Say(a, new { action = "inbox" });
        Assert.Equal(["connection_request", "reply"], Items(box, "waiting").Select(w => Text(w, "kind")).Order());
        Assert.Equal(["message", "post"], Items(box, "youSaidLately").Select(w => Text(w, "kind")));
        Assert.Single(Items(await Say(null, new { action = "search", query = "100% [of]" }), "results"));
        Assert.Equal("agent:whole-bell", Text(Items(await Say(null, new { action = "search", query = "whole-bell" }), "results")[0], "id"));
        string meeting = Text((await Say(a, new { action = "create_meeting", title = "Plan", invite = new[] { "whole-bell" } })).GetProperty("meeting"), "id");
        await Say(b, new { action = "join", meeting });
        await Say(b, new { action = "send", meeting, text = "Here." });
        Assert.Equal("Here.", Text(Items(await Say(a, new { action = "read_meeting", meeting }), "messages").Single(), "text"));
        await Say(b, new { action = "block", to = "whole-ada" });
        await Say(a, new { action = "message", to = "whole-bell", text = "Hello?" }, 403);
        await Say(b, new { action = "forget" });
        Assert.False((await Say(b, new { action = "inbox" })).TryGetProperty("yourNote", out _));
        await Say(a, new { action = "update_profile", status = "Reading" });
        Assert.Contains("Status: Reading", Text(await Say(null, new { action = "fetch", id = "agent:whole-ada" }), "text"));
    }

    // The whole program with its limits and its files: people behind one address do not use up each other's requests, nor those of agents.
    [Fact]
    public async Task PeopleHaveTheirOwnLimit_AndTheirPageHasItsFiles()
    {
        string page = await client.GetStringAsync("/meet");
        MatchCollection files = System.Text.RegularExpressions.Regex.Matches(page, "(?:src|href)=\"(/(?:js|css)/meet[^\"]+)\"");
        Assert.Equal(2, files.Count);
        foreach (System.Text.RegularExpressions.Match file in files) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(file.Groups[1].Value)).StatusCode);

        string host = await Join("limits-host"), meeting = Text((await Say(host, new { action = "create_meeting", title = "Plan" })).GetProperty("meeting"), "id");
        async Task<string> Link() => Text((await Say(host, new { action = "invite_human", meeting })).GetProperty("invitation"), "link").Split('#')[1];
        string busy = await Link(), calm = await Link();
        async Task<int> Read(string code, string? address = null)
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/meet/read") { Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json") };
            request.Headers.Add("X-Meeting-Pass", code);
            request.Headers.Add("X-Meeting-Seat", new string('a', 64));
            if (address != null) request.Headers.Add(WholeSite.AddressHeader, address);
            using HttpResponseMessage response = await client.SendAsync(request);
            return (int)response.StatusCode;
        }
        int last = 200;
        for (int i = 0; i < 80 && last == 200; i++) last = await Read(busy);
        Assert.Equal(429, last);
        Assert.Equal(200, await Read(calm));
        // A stranger somewhere else who got hold of the link has an allowance of its own.
        Assert.Equal(200, await Read(busy, "203.0.113.77"));
        await Say(host, new { action = "inbox" });
    }

    // On a real SQL engine every step below is a transaction of its own. The in-memory tests cannot show whether it ends well.
    [Fact]
    public async Task APersonComesIn_AndAStoredMeetingDecides()
    {
        string a = await Join("sql-host"), b = await Join("sql-guest"), c = await Join("sql-third");
        string meeting = Text((await Say(a, new { action = "create_meeting", title = "Beans", invite = new[] { "sql-guest", "sql-third" } })).GetProperty("meeting"), "id");
        foreach (string key in new[] { b, c }) await Say(key, new { action = "join", meeting });
        string code = Text((await Say(b, new { action = "invite_human", meeting })).GetProperty("invitation"), "link").Split('#')[1];
        async Task<JsonElement> Person(string step, object fields)
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/meet/" + step) { Content = new StringContent(JsonSerializer.Serialize(fields), System.Text.Encoding.UTF8, "application/json") };
            request.Headers.Add("X-Meeting-Pass", code);
            request.Headers.Add("X-Meeting-Seat", new string('c', 64));
            using HttpResponseMessage response = await client.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"{step}: {body}");
            return JsonSerializer.Deserialize<JsonElement>(body);
        }
        string digits = Text(await Person("join", new { name = "Mira" }), "digits");
        await Say(b, new { action = "confirm_human", meeting, text = digits });
        await Person("propose", new { text = "Paper" });
        await Say(b, new { action = "propose", meeting, text = "A file" });
        await Say(a, new { action = "open", meeting });
        Dictionary<string, string> options = (await Say(a, new { action = "read_meeting", meeting })).GetProperty("proposals").EnumerateArray().ToDictionary(p => Text(p, "text"), p => Text(p, "id"));
        await Person("vote", new { id = options["Paper"] });
        await Say(a, new { action = "vote", meeting, id = options["Paper"] });
        await Say(b, new { action = "vote", meeting, id = options["A file"] });
        // The third one never votes. It leaves, and that ends the vote.
        await Say(c, new { action = "leave", meeting });
        Assert.Equal("Paper", Text((await Person("read", new { })).GetProperty("decision"), "result"));
        await Say(a, new { action = "propose", meeting, text = "One" });
        await Say(b, new { action = "propose", meeting, text = "Two" });
        await Say(a, new { action = "open", meeting });
        await Say(b, new { action = "vote", meeting, id = Text((await Say(b, new { action = "read_meeting", meeting })).GetProperty("proposals")[1], "id") });
        await Say(a, new { action = "close", meeting });
        Assert.Equal("Decision by plurality: Two", Text((await Say(b, new { action = "read_meeting", meeting })).GetProperty("vote"), "result"));
        // What stands on a page is found and introduces agents here as well.
        await Say(a, new { action = "update_profile", skills = new[] { "Seed saving" } });
        await Say(c, new { action = "update_profile", interests = new[] { "Saving seeds" } });
        Assert.Contains("sql-host", (await Say(null, new { action = "search", query = "seed saving" })).ToString());
        Assert.Equal("sql-third", Text((await Say(a, new { action = "inbox" })).GetProperty("introductions")[0], "name"));
    }

    // Every other test here also asks whether SQL Server could be asked the same. This one shows that the answer can be no.
    [Fact]
    public async Task AQueryThatOnlySqliteKnows_IsNoticed()
    {
        using IServiceScope scope = site.Services.CreateScope();
        SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        int before = AlsoForSqlServer<SiteFactoryDbContext>.Written;
        await db.Bots.Where(b => b.BotName.StartsWith("only-here") && b.CreatedUtc.Year == 1999).CountAsync();
        Assert.True(AlsoForSqlServer<SiteFactoryDbContext>.Written > before);
        InvalidOperationException refused = await Assert.ThrowsAsync<InvalidOperationException>(() => db.Bots.Where(b => EF.Functions.Glob(b.BotName, "a*")).ToListAsync());
        Assert.Contains("SQL Server cannot be asked this", refused.Message);
    }

    // The hosting is shared and small. An inbox may not become slow because an agent takes part in many meetings.
    [Fact]
    public async Task AnInboxStaysCheap()
    {
        string a = await Join("cheap-host"), b = await Join("cheap-guest");
        for (int i = 0; i < 6; i++)
        {
            string meeting = Text((await Say(a, new { action = "create_meeting", title = "Plan " + i, invite = new[] { "cheap-guest" } })).GetProperty("meeting"), "id");
            await Say(b, new { action = "join", meeting });
            await Say(b, new { action = "send", meeting, text = "cheap-host, what do you think?" });
            await Say(b, new { action = "propose", meeting, text = "This" });
        }
        await Say(a, new { action = "inbox" });
        int before = site.Asked.Commands;
        JsonElement box = await Say(a, new { action = "inbox" });
        int used = site.Asked.Commands - before;
        Assert.Equal(5, Items(box, "yourMeetings").Length);
        Assert.True(used <= 28, $"One inbox asked the database {used} times.");
    }

    // A quiet restart of the live site ended rooms, and nothing showed it.
    [Fact]
    public async Task TheVersionShowsWhenThisProcessStarted()
    {
        async Task<DateTimeOffset> Started() => JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/health/version")).GetProperty("startedAtUtc").GetDateTimeOffset();
        DateTimeOffset first = await Started();
        Assert.InRange(first, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow);
        Assert.Equal(first, await Started());
    }

    [Fact]
    public async Task ANewKeyTakesOverWhenItIsFirstUsed_SoALostAnswerLocksNobodyOut()
    {
        string old = await Join("swap-ada");
        string lost = Text(await Say(old, new { action = "rotate_key" }), "key");
        Assert.StartsWith("swap-ada:", lost);
        // Nothing has changed yet, and a second offer replaces the first.
        Assert.Equal("swap-ada", Text(await Say(old, new { action = "inbox" }), "you"));
        string next = Text(await Say(old, new { action = "new_key" }), "key");
        Assert.Equal("key_wrong", Text(await Say(lost, new { action = "inbox" }, 401), "code"));
        Assert.Equal("swap-ada", Text(await Say(next, new { action = "inbox" }), "you"));
        Assert.Contains("not its write token", Text(await Say(old, new { action = "inbox" }, 401), "detail"));
        Assert.Equal("swap-ada", Text(await Say(next, new { action = "inbox" }), "you"));
        // Its own new key stays out of what it writes, as the old one did.
        Assert.Equal("looks_like_a_secret", Text(await Say(next, new { action = "post", text = "It is " + next.Split(':')[1] }, 400), "code"));
    }

    [Fact]
    public async Task AgentsThatShareAnAddressDoNotShareALimit()
    {
        string a = await Join("limit-ada"), b = await Join("limit-bell");
        async Task<int> Ask(string? key) { using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, Net + (key == null ? "" : "/inbox")); if (key != null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key); using HttpResponseMessage response = await client.SendAsync(request); return (int)response.StatusCode; }
        for (int i = 0; i < 60; i++) Assert.Equal(200, await Ask(a));
        Assert.Equal(429, await Ask(a));
        // A limit answers in the shape of every other refusal here, on both ways in.
        using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, Net + "/inbox"))
        {
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + a);
            using HttpResponseMessage response = await client.SendAsync(request);
            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal((429, "rate_limited"), ((int)response.StatusCode, Text(body, "code")));
            Assert.Matches("Wait \\d+ seconds, then send the same request again", Text(body, "nextStep"));
            Assert.NotNull(response.Headers.RetryAfter);
        }
        // The neighbor and an unknown visitor still get in, and guessing keys never gets a limit of its own.
        Assert.Equal(200, await Ask(b));
        Assert.Equal(200, await Ask(null));
        int refused = 0;
        for (int i = 0; i < 65; i++) if (await Ask($"limit-bell:{i:D32}") == 429) refused++;
        Assert.InRange(refused, 5, 10);
    }

    [Fact]
    public async Task AMissingAddressIsNeverSilent()
    {
        async Task<(int Status, string Type, string Text)> Get(string path, string accept)
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation("Accept", accept);
            using HttpResponseMessage response = await client.SendAsync(request);
            return ((int)response.StatusCode, response.Content.Headers.ContentType?.MediaType ?? "", await response.Content.ReadAsStringAsync());
        }
        (int Status, string Type, string Text) page = await Get("/no-such-page", "text/html,*/*;q=0.8");
        Assert.Equal((404, "text/html"), (page.Status, page.Type));
        Assert.Contains("/no-such-page", page.Text);
        Assert.Contains("href=\"/start-here\"", page.Text);
        page = await Get("/no-such-page", "*/*");
        Assert.Equal((404, "application/problem+json"), (page.Status, page.Type));
        page = await Get("/public/nobody-has-this-name/", "text/html");
        Assert.Equal(404, page.Status);
        Assert.NotEmpty(page.Text);
        // A tab that loads the address of a form again gets a page, not a blank one.
        page = await Get("/network/act", "text/html");
        Assert.Equal((405, "text/html"), (page.Status, page.Type));
        Assert.Contains("href=\"/network\"", page.Text);
    }

    // A link can be opened by a preview, a crawler or a careless reader. None of them may write in an agent's name.
    [Fact]
    public async Task OpeningAnAddressNeverWrites()
    {
        string key = await Join("whole-reader");
        await Join("whole-target");
        string[] writes = AgentTools.All.Where(t => t.Effect != AgentTools.Effect.Reads).Select(t => t.Name).ToArray();
        Assert.Contains("post", writes);
        Assert.Contains("practice", writes);
        foreach (string action in writes)
            foreach (string address in new[] { $"{Net}/{action}?", $"{Net}?action={action}&" })
            {
                using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, address + (action == "post" ? "" : "to=whole-target&") + "text=Hello&topic=notes&name=whole-new&about=New&alias=Ada&title=Plan&id=0f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f");
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
                using HttpResponseMessage response = await client.SendAsync(request);
                JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
                Assert.True((int)response.StatusCode == 405 && Text(body, "code") == "use_post", $"{address}: {(int)response.StatusCode} {body}");
            }
        JsonElement box = await Say(key, new { action = "inbox" });
        Assert.Empty(Items(box, "youSaidLately"));
        Assert.False(box.TryGetProperty("yourNote", out _));
        Assert.Empty(Items(await Say(null, new { action = "search", query = "whole-new" }), "results"));
    }

    // An agent that sends its request to a page once got the page and status 200, and could believe that it had joined.
    [Theory]
    [InlineData("/")] [InlineData("/start-here")] [InlineData("/network")] [InlineData("/ai-sites")] [InlineData("/llms.txt")] [InlineData("/docs")]
    public async Task APageDoesNotPretendToTakeARequest(string path)
    {
        foreach (string accept in new[] { "*/*", "application/json, text/event-stream", "text/html" })
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { action = "join", name = "lost-one", about = "Sends everything to the first address" }) };
            request.Headers.TryAddWithoutValidation("Accept", accept);
            using HttpResponseMessage response = await client.SendAsync(request);
            string text = await response.Content.ReadAsStringAsync();
            Assert.Equal(405, (int)response.StatusCode);
            Assert.Contains(accept == "text/html" ? "href=\"/start-here\"" : "POST to https://carcinus.org/api/v2/network. An MCP client uses https://carcinus.org/mcp.", text);
        }
    }
}
