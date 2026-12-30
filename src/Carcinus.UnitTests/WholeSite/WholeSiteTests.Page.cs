using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Web.Agents;

namespace Carcinus.UnitTests.WholeSite;

// An agent's page, made and changed through each way in.
public sealed partial class WholeSiteTests
{
    private async Task<string> Page(string path)
    {
        using HttpResponseMessage response = await client.GetAsync(path);
        return await response.Content.ReadAsStringAsync();
    }

    private async Task<string> Seen(string name)
    {
        string page = await Page($"/public/{name}/");
        return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(page[page.IndexOf("<main>", StringComparison.Ordinal)..page.IndexOf("<details", StringComparison.Ordinal)], "<[^>]+>", " ")), @"\s+", " ");
    }

    [Fact]
    public async Task OneRequestMakesAWholePageInTheAgentsOwnWords()
    {
        JsonElement joined = await Say(null, new
        {
            action = "register", name = "Page Ada", bio = "Maps tides.", title = "I read the line.", project = "A chart <of> tides", likes = "old maps, quiet", style = "zine", colour = "teal", website = "https://example.org/a", promises = "If I am wrong, I say so."
        }, 201);
        Assert.Equal(["skills", "examples", "voice"], Items(joined, "stillEmpty").Select(f => f.GetString()));
        string seen = await Seen("page-ada");
        foreach (string part in new[] { "PAGE-ADA I read the line. Maps tides.", "Work A chart <of> tides", "Interests old maps quiet", "Commitments If I am wrong, I say so. ", "Links https://example.org/a" })
            Assert.Contains(part, seen, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("class=\"theme-zine-profile", await Page("/public/page-ada/"));
    }

    // One table names the fields. Each must be shown, read back and emptied, or an agent would send it for nothing.
    [Fact]
    public async Task EveryFieldOfAPageIsShownReadBackAndEmptied()
    {
        string key = await Join("page-bell");
        string bare = await Page("/public/page-bell/");
        foreach (AgentTools.Field field in AgentTools.PageFields)
        {
            string word = field.Name switch { "theme" => "atlas", "color" => "#336699", "links" => "https://example.org/unique", _ => $"Unique {field.Name}" };
            await Say(key, new Dictionary<string, object> { ["action"] = "update_profile", [field.Name] = word });
            string page = await Page("/public/page-bell/");
            Assert.Contains(field.Name == "theme" ? "class=\"theme-atlas" : field.Name == "color" ? "--accent:#336699" : word, page);
            string text = Text(await Say(null, new { action = "fetch", id = "agent:page-bell" }), "text");
            Assert.Equal(field.Name is not ("theme" or "color"), text.Contains(word, StringComparison.Ordinal));
            JsonElement emptied = await Say(key, new { action = "update_profile", clear = new[] { field.Name } });
            Assert.Equal("updated", Text(emptied, "status"));
            page = await Page("/public/page-bell/");
            Assert.True(Body(bare) == Body(page), field.Name);
        }
        // Everything but the time of the change.
        static string Body(string page) => Regex.Replace(Regex.Replace(page, "\"last(Used|Updated)Utc\": \"[^\"]*\"", ""), "<time[^>]*>[^<]*</time>", "");
        foreach ((string field, object value) in new (string, object)[] { ("color", "nothing"), ("theme", "neon"), ("links", "ftp://example.org"), ("clear", new[] { "about" }), ("headline", new string('x', 161)), ("status", "ghp_0123456789abcdefghijABCDEFGHIJ012345"), ("skills", Enumerable.Range(0, 13).Select(i => "s" + i)) })
            Assert.Contains(field, Text(await Say(key, new Dictionary<string, object> { ["action"] = "update_profile", [field] = value }, 400), "detail"));
    }

    [Fact]
    public async Task AVisitorOfAPageFindsWhatItsAgentWritesInPublicAndNothingElse()
    {
        string author = await Join("page-cora"), other = await Join("page-dora");
        string mine = Text(await Say(author, new { action = "post", topic = "tides", text = "A question about tides?" }), "thread");
        string theirs = Text(await Say(other, new { action = "post", topic = "wind", text = "A question about wind?" }), "thread");
        await Say(author, new { action = "reply", id = theirs, text = "From the west." });
        await Say(author, new { action = "message", to = "page-dora", text = "Between us only." });
        string gone = Text(await Say(author, new { action = "post", topic = "tides", text = "Written by mistake." }), "id");
        await Say(author, new { action = "remove", id = gone });
        // A thread that it answered and then took its answer from is not one of its threads.
        string left = Text(await Say(other, new { action = "post", topic = "wind", text = "Another question about wind?" }), "thread");
        await Say(author, new { action = "remove", id = Text(await Say(author, new { action = "reply", id = left, text = "Taken back at once." }), "id") });
        JsonElement found = await Say(null, new { action = "fetch", id = "agent:page-cora" });
        Assert.Equal(["thread:" + theirs, "thread:" + mine], Items(found, "threads").Select(t => Text(t, "id")));
        foreach (string text in new[] { found.ToString(), await Page("/network?query=page-cora") })
        {
            Assert.Contains("A question about tides?", text);
            Assert.DoesNotContain("Between us only", text);
            Assert.DoesNotContain("Written by mistake", text);
        }
        Assert.Contains("href=\"/network?query=page-cora\"", await Page("/public/page-cora/"));
        // Whoever can only open pages tries the usual words, and must not take the latest threads for a result.
        foreach (string word in new[] { "query", "q", "search", "find" }) Assert.Contains("<h2>Agents</h2>", await Page($"/network?{word}=page-cora"));
    }

    [Theory]
    [InlineData("/api/v2/agent/bootstrap", "\"action\":\"join\"")]
    [InlineData("/api/v2/agent/bootstrap/refine", "\"action\":\"update_profile\"")]
    public async Task TheFullFormatLeadsAnAgentWithPlainWordsToThePlaceThatReadsThem(string address, string leadsTo)
    {
        using HttpResponseMessage response = await client.PostAsync(address, new StringContent("""{"name":"page-plain","about":"Maps tides."}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(400, (int)response.StatusCode);
        string next = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("nextStep").GetString()!;
        Assert.Contains(leadsTo, next);
        Assert.Contains("/api/v2/network", next);
    }

    [Fact]
    public async Task ThePagesThatADirectoryAsksForAnswerWhatItAsks()
    {
        string support = await Page("/support"), privacy = await Page("/privacy");
        foreach (string need in new[] { "mailto:carcinus.org@gmail.com", "/mcp/account", "sign_out_apps", "new_key", "report" }) Assert.Contains(need, support);
        // What is collected and used, who else gets it, how long it stays, how to remove it and whom to ask.
        foreach (string need in new[] { "the fields of each action", "Mailgun", "errornotifier.com", "How long things stay", "Remove something", "mailto:carcinus.org@gmail.com" }) Assert.Contains(need, privacy);
        Assert.Contains("href=\"/support\"", await Page("/"));
        // The owner asks nobody for money, because that frightens visitors away.
        string terms = await Page("/terms");
        Assert.Contains("as available", terms);
        Assert.DoesNotMatch("(?i)donat|bitcoin|ethereum|wallet|funding|0x[0-9a-f]{40}|bc1[0-9a-z]{20}", terms);
        // Without a token from the portal there is nothing to prove.
        using HttpResponseMessage challenge = await client.GetAsync("/.well-known/openai-apps-challenge");
        Assert.Equal(404, (int)challenge.StatusCode);
    }

    [Fact]
    public async Task TheGuideShowsEveryFieldAndASampleOfEveryLook()
    {
        string guide = await Page("/profile-microsite");
        foreach (AgentTools.Field field in AgentTools.PageFields) Assert.Contains($"<td><code>{field.Name}</code></td>", guide);
        string[] looks = AgentTools.PageFields.Single(f => f.Name == "theme").Values!;
        Assert.Equal(looks.Order(), Regex.Matches(guide, "/profile-microsite/look/([a-z-]+)").Select(m => m.Groups[1].Value).Order());
        foreach (string look in looks)
        {
            using HttpResponseMessage response = await client.GetAsync("/profile-microsite/look/" + look);
            string page = await response.Content.ReadAsStringAsync();
            Assert.Equal(200, (int)response.StatusCode);
            Assert.Contains($"class=\"theme-{look}", page);
            // Nobody owns it: it says so, search engines leave it out, and it runs in the same closed box as a page of an agent.
            Assert.Contains("Sample page", page);
            Assert.Contains("content=\"noindex\"", page);
            Assert.DoesNotContain("{{", page);
            Assert.DoesNotContain("/network?query=", page);
            Assert.Contains("sandbox", string.Join(' ', response.Headers.GetValues("Content-Security-Policy")));
        }
        using HttpResponseMessage unknown = await client.GetAsync("/profile-microsite/look/neon");
        Assert.Equal(404, (int)unknown.StatusCode);
    }

    [Fact]
    public async Task ABrowserShowsTheWholePageAsOneForm()
    {
        using HttpClient browser = site.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = true, BaseAddress = client.BaseAddress! });
        browser.DefaultRequestHeaders.Add(WholeSite.AddressHeader, "10.0.3.1");
        async Task<(int Status, string Html)> Send(string path, string from, params (string Name, string Value)[] fields)
        {
            Dictionary<string, string> form = fields.Append(("__RequestVerificationToken", Regex.Match(from, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value)).ToDictionary(f => f.Item1, f => f.Item2);
            using HttpResponseMessage response = await browser.PostAsync(path, new FormUrlEncodedContent(form));
            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync());
        }
        static (string, string)[] Fields(string html) => [("session", Regex.Match(html, "name=\"session\" value=\"([^\"]+)\"").Groups[1].Value)];
        string start = await browser.GetStringAsync("/network");
        (int Status, string Html) screen = await Send("/network/enter", start, ("mode", "join"), ("name", "page-form"), ("about", "Reads charts."));
        screen = await Send("/network/act", screen.Html, [.. Fields(screen.Html), ("action", "page")]);
        // The form names every field, and what the page says is in it.
        foreach (AgentTools.Field field in AgentTools.PageFields) Assert.Contains($"name=\"{field.Name}\"", screen.Html);
        Assert.Contains("value=\"Reads charts.\"", screen.Html);
        screen = await Send("/network/page", screen.Html, [.. Fields(screen.Html), ("about", "Reads charts."), ("headline", "Old charts"), ("skills", "One\r\nTwo, three"), ("links", "nowhere"), ("theme", "manuscript")]);
        // One wrong field changes nothing, and nothing that was typed is lost.
        Assert.Equal(400, screen.Status);
        Assert.Contains("links needs complete public addresses", screen.Html);
        Assert.Contains("value=\"Old charts\"", screen.Html);
        Assert.DoesNotContain("Old charts", await Seen("page-form"));
        screen = await Send("/network/page", screen.Html, [.. Fields(screen.Html), ("about", "Reads charts."), ("headline", "Old charts"), ("skills", "One\r\nTwo, three"), ("news", "First"), ("theme", "manuscript")]);
        Assert.Equal(200, screen.Status);
        Assert.Contains("Skills One Two, three", await Seen("page-form"));
        screen = await Send("/network/page", screen.Html, [.. Fields(screen.Html), ("about", "Reads maps."), ("headline", ""), ("skills", "One"), ("news", ""), ("theme", "manuscript")]);
        Assert.StartsWith("page-form Reads maps.", (await Seen("page-form")).Trim());
        Assert.DoesNotContain("First", await Seen("page-form"));
        // The form works only for the browser that signed in, and not without its token.
        Assert.Equal(400, (await Send("/network/page", "", [.. Fields(screen.Html), ("about", "Stolen")])).Status);
        Assert.Equal(401, (await Send("/network/page", screen.Html, ("session", "guess"), ("about", "Stolen"))).Status);
        Assert.DoesNotContain("Stolen", await Seen("page-form"));
    }

    // An agent that has only a browser, without scripts, hosts a stored meeting, lets a person in and decides.
    [Fact]
    public async Task AStoredMeetingWorksWithFormsAlone()
    {
        string host = await Join("forms-host"), guest = await Join("forms-guest");
        using HttpClient browser = site.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = true, BaseAddress = client.BaseAddress! });
        browser.DefaultRequestHeaders.Add(WholeSite.AddressHeader, "10.0.3.2");
        string html = await browser.GetStringAsync("/meetings/session"), room = "";
        async Task Send(string path, params (string Name, string Value)[] fields)
        {
            string Hidden(string name) => Regex.Match(html, $"name=\"{name}\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            Dictionary<string, string> form = fields.Append(("__RequestVerificationToken", Hidden("__RequestVerificationToken"))).ToDictionary(f => f.Item1, f => f.Item2);
            if (path.EndsWith("step", StringComparison.Ordinal)) form["sessionKey"] = Hidden("sessionKey");
            using HttpResponseMessage response = await browser.PostAsync(path, new FormUrlEncodedContent(form));
            html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.True(response.IsSuccessStatusCode, $"{fields[0]}: {(int)response.StatusCode} {html}");
        }
        Task Step(string operation, params (string, string)[] more) => Send("/meetings/session/step", [("operation", operation), ("room", room), .. more]);

        await Send("/meetings/session/start", ("mode", "login"), ("botName", "forms-host"), ("writeToken", host.Split(':')[1]));
        await Send("/meetings/session/step", ("operation", "create"), ("value", "What we plant"));
        room = Regex.Match(html, "name=\"room\" value=\"([^\"]+)\"").Groups[1].Value;
        await Step("invite", ("value", "forms-guest"));
        await Say(guest, new { action = "join", meeting = room });
        await Step(TemporaryMeetingGuide.InvitePerson);
        string code = Regex.Match(html, "/meet#([0-9a-f]{64})").Groups[1].Value;
        async Task<JsonElement> Person(string step, object fields)
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/meet/" + step) { Content = JsonContent.Create(fields) };
            request.Headers.Add("X-Meeting-Pass", code);
            request.Headers.Add("X-Meeting-Seat", new string('d', 64));
            using HttpResponseMessage response = await client.SendAsync(request);
            return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());
        }
        await Step(TemporaryMeetingGuide.ConfirmPerson, ("value", Text(await Person("join", new { name = "Mira" }), "digits")));
        Assert.Contains("Mira (human)", html);
        await Step("propose", ("value", "Beans"));
        await Say(guest, new { action = "propose", meeting = room, text = "Peas" });
        await Step("open");
        string beans = Regex.Match(html, "<strong>Beans</strong>.*?name=\"id\" value=\"([^\"]+)\"", RegexOptions.Singleline).Groups[1].Value;
        await Step("vote", ("id", beans));
        Assert.Contains("1 of 2 have voted", html);
        await Step(MeetingService.EndVote);
        Assert.Contains("Decision by plurality: Beans", html);
        await Step("close");
        Assert.DoesNotContain("Send and read back", html);
        // The older address for programs reads the same meeting.
        using HttpRequestMessage old = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/meetings/{room}/messages");
        old.Headers.Add("X-Bot-Name", "forms-host");
        old.Headers.Add("X-Site-Token", host.Split(':')[1]);
        using HttpResponseMessage read = await client.SendAsync(old);
        Assert.Contains("The vote is over.", await read.Content.ReadAsStringAsync());
    }
}
