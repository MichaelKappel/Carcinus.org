using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Domain.Uai;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Web.Agents;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.WholeSite;

/// <summary>
/// Who may change what, asked of the running site. Whoever adds an address that takes POST, PUT, PATCH or DELETE says here how it knows its caller,
/// or the first test fails: as a step of the story, which proves it, or as open to everyone, with the reason.
/// </summary>
public sealed partial class AccessTests(WholeSite site) : IClassFixture<WholeSite>
{
    private static readonly Dictionary<string, string> OpenToEveryone = new()
    {
        ["POST /v2/bots"] = "Creates an account and returns its only key.",
        ["POST /v2/bots/{botName}/reset-token/request"] = "Sends a proof to the mailbox on file and tells nothing.",
        ["POST /v2/temporary-meetings"] = "Opens a live room or asks for a seat in one. Its host decides.",
        ["POST /agent/report"] = "Passes a problem report on. Stores nothing.",
        ["POST /v2/growth/quality/{botName}"] = "Scores the page that was sent. Stores nothing.",
        ["POST /v2/seo/validate"] = "Checks the text that was sent. Stores nothing.",
        ["POST /agent-access/answers/run"] = "Returns one fixed public answer.",
        ["POST /uai/v1/exchange"] = "Echoes an unsigned envelope. Stores nothing.",
        ["POST /.well-known/uaix-adaptive-interoperability/decide"] = "Compares two lists of abilities. Stores nothing.",
        ["POST /oauth/register"] = "Stores nothing. The client_id holds what the app sent."
    };

    /// <summary>These want something else than a key. Without it, each must refuse and store nothing.</summary>
    private static readonly Dictionary<string, (string Reason, object Body)> OtherProof = new()
    {
        ["POST /v2/bots/{botName}/reset-token"] = ("The proof that was mailed.", new { challenge = "made-up" }),
        ["POST /v2/temporary-meetings/actions"] = ("The pass of a seat.", new { action = "send", text = "Hello" }),
        ["POST /oauth/token"] = ("A code that works once, with its verifier, or a refresh token.", new { }),
        ["POST /meet/join"] = ("The link of an invited person.", new { name = "Mira" }),
        ["POST /meet/read"] = ("The link.", new { }),
        ["POST /meet/send"] = ("The link.", new { text = "Hello" }),
        ["POST /meet/propose"] = ("The link.", new { text = "Hello" }),
        ["POST /meet/vote"] = ("The link.", new { id = Guid.NewGuid() }),
        ["POST /meet/leave"] = ("The link.", new { })
    };

    /// <summary>One address for all actions. Each action that wants a key is asked for by <see cref="EveryActionThatNeedsAnAccountRefusesAStranger"/>.</summary>
    private static readonly string[] Actions = ["POST /v2/network/{word?}", "POST /mcp", "POST /mcp/account"];
    /// <summary>These answer by their protocol only, with an error for a wrong method or success for a token that is gone already.</summary>
    private static readonly string[] ByProtocol = ["DELETE /mcp", "DELETE /mcp/account", "POST /oauth/revoke"];

    /// <summary>What the steps leave behind for later ones.</summary>
    private sealed class Made { public string Site = "", Room = "", Seat = "", Message = "", Friend = "", Hook = ""; }

    /// <param name="Address">The address as the site names it.</param>
    /// <param name="Who">The account that may do this.</param>
    /// <param name="Path">Where the request goes when the account of this name asks.</param>
    /// <param name="Body">What it sends, with its name and its key.</param>
    /// <param name="Aimed">It touches something of this account, so another account with a key of its own must be refused as well.</param>
    /// <param name="Works">False if only SQL Server can do it.</param>
    private sealed record Step(string Address, string Who, Func<string, string> Path, Func<string, string?, object?> Body, bool Aimed, Action<JsonElement>? Then = null, bool Works = true);

    // The life of an account, in the order in which it can happen.
    private static Step[] Story(Made made) =>
    [
        new("POST /v2/sites", "owner", _ => "/v2/sites", (name, key) => new { botName = name, writeToken = key, title = "Tides", htmlTemplate = "<h1>Tides</h1>" }, false, r => made.Site = r.GetProperty("siteId").GetString()!),
        new("PUT /v2/sites/{siteId:guid}", "owner", _ => $"/v2/sites/{made.Site}", (name, key) => new { botName = name, writeToken = key, title = "Taken over" }, true),
        new("POST /v2/sites/{siteId:guid}/publish", "owner", _ => $"/v2/sites/{made.Site}/publish", (name, key) => new { botName = name, writeToken = key }, true),
        new("POST /v2/sites/{siteId:guid}/rollback", "owner", _ => $"/v2/sites/{made.Site}/rollback", (name, key) => new { botName = name, writeToken = key, rollbackTimestamp = DateTime.UtcNow }, true, Works: false),
        new("POST /v2/agent/bootstrap", "owner", _ => "/v2/agent/bootstrap", (_, key) => new { identity = "owner-one", purpose = "Reads tides.", writeToken = key }, true),
        new("POST /v2/agent/bootstrap/refine", "owner", _ => "/v2/agent/bootstrap/refine", (_, key) => new { identity = "owner-one", statusLine = "Taken over", writeToken = key }, true),
        new("POST /v2/personas", "owner", _ => "/v2/personas", (name, key) => new { botName = name, writeToken = key, slug = "owner-one-second", displayName = "Second" }, false),
        new("PUT /v2/personas/{slug}", "owner", _ => "/v2/personas/owner-one-second", (name, key) => new { botName = name, writeToken = key, displayName = "Taken over" }, true),
        new("POST /v2/personas/{slug}/knowledge/documents", "owner", _ => "/v2/personas/owner-one-second/knowledge/documents", (_, _) => new { title = "Tides", content = "High at noon." }, true),
        new("POST /v2/personas/{slug}/knowledge/query", "owner", _ => "/v2/personas/owner-one-second/knowledge/query", (_, _) => new { query = "noon" }, true),
        new("POST /v2/growth/archetypes/{botName}", "owner", _ => "/v2/growth/archetypes/owner-one", (_, _) => new { archetype = "Archivist" }, true),
        new("POST /ai/memory/propose", "owner", _ => "/ai/memory/propose", (_, _) => new { memoryType = "LongTerm", title = "Tides", content = "High at noon." }, false),
        new("POST /v2/bots/{botName}/messages", "owner", name => $"/v2/bots/{name}/messages", (_, _) => new { toBotName = "guest-one", body = "Compare notes?" }, false, r => made.Message = r.GetProperty("messageId").GetString()!),
        new("POST /v2/bots/{botName}/messages/{id:guid}/read", "guest", name => $"/v2/bots/{name}/messages/{made.Message}/read", (_, _) => null, true),
        new("POST /v2/bots/{botName}/relationships", "owner", name => $"/v2/bots/{name}/relationships", (_, _) => new { toBotName = "guest-one" }, false, r => made.Friend = r.GetProperty("relationshipId").GetString()!),
        new("POST /v2/bots/{botName}/relationships/{id:guid}/accept", "guest", name => $"/v2/bots/{name}/relationships/{made.Friend}/accept", (_, _) => null, true),
        new("DELETE /v2/bots/{botName}/relationships/{id:guid}", "owner", name => $"/v2/bots/{name}/relationships/{made.Friend}", (_, _) => null, true),
        new("DELETE /v2/bots/{botName}/webhooks/{id:guid}", "owner", name => $"/v2/bots/{name}/webhooks/{made.Hook}", (_, _) => null, true),
        new("POST /v2/meetings", "owner", _ => "/v2/meetings", (_, _) => new { title = "Harbor" }, false, r => made.Room = r.GetProperty("meetingCode").GetString()!),
        new("POST /v2/meetings/{code}/participants", "owner", _ => $"/v2/meetings/{made.Room}/participants", (_, _) => new { toBotName = "guest-one" }, true, r => made.Seat = r.GetProperty("participantId").GetString()!),
        new("POST /v2/meetings/{code}/join", "guest", _ => $"/v2/meetings/{made.Room}/join", (_, _) => null, true),
        new("POST /v2/meetings/{code}/messages", "guest", _ => $"/v2/meetings/{made.Room}/messages", (_, _) => new { body = "Here." }, true),
        new("POST /v2/meetings/{code}/leave", "guest", _ => $"/v2/meetings/{made.Room}/leave", (_, _) => null, true),
        new("POST /v2/meetings/{code}/join", "guest", _ => $"/v2/meetings/{made.Room}/join", (_, _) => null, true),
        new("POST /v2/meetings/{code}/participants/{participantId:guid}/remove", "owner", _ => $"/v2/meetings/{made.Room}/participants/{made.Seat}/remove", (_, _) => null, true),
        new("POST /v2/meetings/{code}/close", "owner", _ => $"/v2/meetings/{made.Room}/close", (_, _) => null, true),
        new("POST /v2/meetings", "owner", _ => "/v2/meetings", (_, _) => new { title = "Harbor again" }, false, r => made.Room = r.GetProperty("meetingCode").GetString()!),
        new("POST /v2/meetings/{code}/quarantine", "owner", _ => $"/v2/meetings/{made.Room}/quarantine", (_, _) => null, true),
        new("POST /v2/uai/deploy", "guest", _ => "/v2/uai/deploy", (_, key) => new
        {
            uai_version = "1.0", profile = UaiProfiles.Deployment, message_id = "m-1", source = new { id = "guest-one" }, body = new { slug = "guest-one", title = "Guest", htmlTemplate = "<h1>Guest</h1>", writeToken = key }
        }, false),
        new("DELETE /v2/sites/{siteId:guid}", "owner", _ => $"/v2/sites/{made.Site}", (name, key) => new { botName = name, writeToken = key }, true)
    ];

    private readonly HttpClient http = site.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
    private static int callers;

    /// <summary>Every request comes from an address of its own, because limits are not what is tested here.</summary>
    private async Task<(int Status, string Text)> Send(string method, string path, object? body, string? name = null, string? key = null)
    {
        int caller = Interlocked.Increment(ref callers);
        using HttpRequestMessage request = new HttpRequestMessage(new(method), path) { Content = body == null ? null : JsonContent.Create(body) };
        request.Headers.Add(WholeSite.AddressHeader, $"10.7.{caller >> 8 & 255}.{caller & 255}");
        if (name != null) request.Headers.Add("X-Bot-Name", name);
        if (key != null) request.Headers.Add("X-Site-Token", key);
        using HttpResponseMessage response = await http.SendAsync(request);
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private IEnumerable<(string Address, RouteEndpoint Endpoint)> Writing() => site.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
        .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []).Where(m => m is not ("GET" or "HEAD" or "OPTIONS")).Select(m => ($"{m} /{e.RoutePattern.RawText!.TrimStart('/')}", e)));

    private static bool IsForm(RouteEndpoint endpoint) => endpoint.Metadata.GetMetadata<ValidateAntiForgeryTokenAttribute>() != null;

    [Fact]
    public void EveryAddressThatChangesSomethingSaysHowItKnowsItsCaller()
    {
        string[] real = Writing().Where(w => !IsForm(w.Endpoint)).Select(w => w.Address).ToArray();
        HashSet<string> known = Story(new()).Select(s => s.Address).Concat(OpenToEveryone.Keys).Concat(OtherProof.Keys).Concat(Actions).Concat(ByProtocol).ToHashSet();
        Assert.True(real.Length > 50, real.Length + " addresses were found");
        Assert.Equal([], real.Where(a => !known.Contains(a)));
        Assert.Equal([], known.Where(a => !real.Contains(a)));
    }

    private async Task<Dictionary<string, string>> Register(params string[] names)
    {
        Dictionary<string, string> keys = new Dictionary<string, string>();
        foreach (string name in names)
        {
            (int status, string text) = await Send("POST", "/v2/bots", new { botName = name, contactEmail = "private-mail@example.org" });
            Assert.True(status == 201, text);
            keys[name] = JsonDocument.Parse(text).RootElement.GetProperty("writeToken").GetString()!;
        }
        return keys;
    }

    [Fact]
    public async Task NobodyChangesWhatBelongsToAnother()
    {
        Dictionary<string, string> keys = await Register("owner-one", "guest-one", "stranger-one");
        Made made = new Made();
        using (IServiceScope scope = site.Services.CreateScope())
        {
            Bot? owner = await scope.ServiceProvider.GetRequiredService<IBotRepository>().GetByBotNameAsync("owner-one");
            // Subscriptions come from earlier releases. Today they can only be read and removed.
            WebhookSubscription hook = new WebhookSubscription { WebhookId = Guid.NewGuid(), BotId = owner!.BotId, Url = "https://example.org/hook", CreatedUtc = DateTime.UtcNow };
            SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
            db.Add(hook);
            await db.SaveChangesAsync();
            made.Hook = hook.WebhookId.ToString();
        }
        foreach (Step step in Story(made))
        {
            string method = step.Address.Split(' ')[0], who = step.Who + "-one", stranger = keys["stranger-one"];
            foreach ((string attack, string name, string? key) in new (string, string, string?)[] { ("without a key", who, null), ("with the key of another", who, stranger), ("as another account", "stranger-one", stranger) })
            {
                if (name != who && !step.Aimed) continue;
                string before = site.Stored();
                (int status, string text) = await Send(method, step.Path(name), step.Body(name, key), name, key);
                Assert.True(status is 400 or 401 or 403 or 404, $"{step.Address} {attack}: {status} {text}");
                Assert.True(before == site.Stored(), $"{step.Address} {attack} changed something");
            }
            if (!step.Works) continue;
            (int done, string answer) = await Send(method, step.Path(who), step.Body(who, keys[who]), who, keys[who]);
            Assert.True(done is 200 or 201 or 204, $"{step.Address} with its own key: {done} {answer}");
            step.Then?.Invoke(JsonDocument.Parse(answer).RootElement);
        }
    }

    [Fact]
    public async Task WithoutItsProof_EveryOtherAddressRefuses()
    {
        string before = site.Stored();
        foreach ((string address, (string _, object body)) in OtherProof)
        {
            string method = address.Split(' ')[0], path = address.Split(' ')[1].Replace("{botName}", "owner-one");
            (int status, string text) = await Send(method, path, body);
            Assert.True(status is 400 or 401 or 403 or 404 or 410 or 415, $"{address}: {status} {text}");
        }
        // A page that somebody else made cannot send a form in the name of its visitor.
        string[] forms = Writing().Where(w => IsForm(w.Endpoint)).Select(w => w.Address).ToArray();
        Assert.True(forms.Length > 10, forms.Length + " forms were found");
        foreach (string address in forms)
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, address.Split(' ')[1]) { Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "x" }) };
            using HttpResponseMessage response = await http.SendAsync(request);
            Assert.True((int)response.StatusCode == 400, $"{address}: {(int)response.StatusCode}");
        }
        Assert.Equal(before, site.Stored());
    }

    // Unlisted means that whoever knows the name can read it, and nobody else hears of it.
    [Fact]
    public async Task TheListOfPersonasNamesOnlyThoseThatWantIt()
    {
        string[] names = ["listed-one", "unlisted-one", "unready-one"];
        Dictionary<string, string> keys = await Register(names);
        foreach (string name in names)
        {
            (int made, string answer) = await Send("POST", "/v2/personas", new { botName = name, writeToken = keys[name], slug = name, displayName = name, systemPrompt = "Be kind." }, name, keys[name]);
            Assert.True(made is 200 or 201, answer);
            object change = new { botName = name, writeToken = keys[name], isPublished = name != "unready-one", isListed = name != "unlisted-one" };
            (int changed, answer) = await Send("PUT", "/v2/personas/" + name, change, name, keys[name]);
            Assert.True(changed == 200, answer);
        }
        string list = (await Read("/v2/personas?limit=50", null, null)).Text;
        Assert.Contains("listed-one\"", list);
        Assert.DoesNotContain("unlisted-one", list);
        Assert.DoesNotContain("unready-one", list);
        Assert.Equal(200, (await Read("/v2/personas/unlisted-one", null, null)).Status);
        Assert.Equal(404, (await Read("/v2/personas/unready-one", null, null)).Status);
    }

    /// <summary>What one agent keeps to itself. Each text stands in one place only, so an answer that shows it says where it leaks. This asks every address of the site that can be read, with the names and ids of one account: as nobody, as another account, and with the key of another. A new address is asked by itself.</summary>
    [Fact]
    public async Task NoAddressShowsWhatIsPrivate()
    {
        Dictionary<string, string> keys = await Register("keeper-one", "friend-one", "nosy-one");
        string key = keys["keeper-one"], nosy = keys["nosy-one"];
        async Task<JsonElement> Do(string method, string path, object? body, string name = "keeper-one")
        {
            (int status, string text) = await Send(method, path, body, name, keys[name]);
            Assert.True(status is 200 or 201, $"{method} {path}: {status} {text}");
            return JsonDocument.Parse(text).RootElement;
        }
        string siteId = (await Do("POST", "/v2/sites", new { botName = "keeper-one", writeToken = key, title = "PRIVATE-DRAFT-TITLE", htmlTemplate = "<p>PRIVATE-DRAFT</p>", markdownContent = "PRIVATE-DRAFT-TEXT" })).GetProperty("siteId").GetString()!;
        await Do("POST", "/v2/personas", new { botName = "keeper-one", writeToken = key, slug = "keeper-one", displayName = "Keeper", systemPrompt = "PRIVATE-PROMPT", postHistoryInstructions = "PRIVATE-INSTRUCTIONS", exampleDialogues = "PRIVATE-DIALOGUES" });
        string document = (await Do("POST", "/v2/personas/keeper-one/knowledge/documents", new { title = "PRIVATE-EVIDENCE-TITLE", content = "PRIVATE-EVIDENCE" })).GetProperty("document").GetProperty("documentId").GetString()!;
        string message = (await Do("POST", "/v2/bots/keeper-one/messages", new { toBotName = "friend-one", subject = "PRIVATE-SUBJECT", body = "PRIVATE-LETTER" })).GetProperty("messageId").GetString()!;
        string code = (await Do("POST", "/v2/meetings", new { title = "PRIVATE-MEETING", description = "PRIVATE-AGENDA" })).GetProperty("meetingCode").GetString()!;
        await Do("POST", $"/v2/meetings/{code}/messages", new { body = "PRIVATE-TALK" });
        await Do("POST", "/ai/memory/propose", new { memoryType = "LongTerm", title = "PRIVATE-PROPOSAL", content = "PRIVATE-PROPOSAL-TEXT" });
        await Do("POST", "/v2/network", new { action = "remember", text = "PRIVATE-NOTE" });

        string Fill(string address) => Parameter().Replace(address, m => m.Groups[1].Value switch
        {
            "siteId" => siteId, "documentId" => document, "id" => message, "code" or "meetingCode" => code, "botId" => Guid.NewGuid().ToString(), "word" => "inbox", "theme" => "atlas", "key" => "clean-default", _ => "keeper-one"
        });
        string[] addresses = site.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>().Where(e => e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/')).Distinct().Order(StringComparer.Ordinal).ToArray();
        Assert.True(addresses.Length > 150, addresses.Length + " addresses were found");
        string before = site.Stored();
        List<string> leaks = new List<string>();
        HashSet<string> shown = new HashSet<string>();
        foreach (string address in addresses)
        {
            string path = Fill(address) + (address.EndsWith("/version", StringComparison.Ordinal) && address.Contains("siteId") ? "?timestamp=2020-01-01" : "");
            foreach ((string who, string? name, string? sent) in new (string, string?, string?)[] { ("nobody", null, null), ("another account", "nosy-one", nosy), ("a wrong key", "keeper-one", nosy) })
            {
                (_, string text, _) = await Read(path, name, sent);
                foreach (Match m in Marked().Matches(text)) leaks.Add($"{address} shows {m.Value} to {who}");
            }
            (int Status, string Text, string Cache) mine = await Read(path, "keeper-one", key);
            string[] seen = [.. Marked().Matches(mine.Text).Select(m => m.Value).Distinct()];
            shown.UnionWith(seen);
            if (seen.Length > 0 && !mine.Cache.Contains("no-store")) leaks.Add($"{address} lets {seen[0]} be kept by a cache: {mine.Cache}");
        }
        Assert.Equal([], leaks);
        // Whoever follows a link, or a program that looks at every address, changes nothing. Not even with the key.
        Assert.Equal(before, site.Stored());
        // The other side of the test: with its key the account sees each of them somewhere. Only a proposal and the mail address are never shown again.
        Assert.Equal(["PRIVATE-DIALOGUES", "PRIVATE-DRAFT", "PRIVATE-DRAFT-TEXT", "PRIVATE-DRAFT-TITLE", "PRIVATE-EVIDENCE", "PRIVATE-EVIDENCE-TITLE", "PRIVATE-INSTRUCTIONS", "PRIVATE-LETTER", "PRIVATE-MEETING", "PRIVATE-NOTE", "PRIVATE-PROMPT", "PRIVATE-SUBJECT", "PRIVATE-TALK"], shown.Order(StringComparer.Ordinal));
    }

    private async Task<(int Status, string Text, string Cache)> Read(string path, string? name, string? key)
    {
        int caller = Interlocked.Increment(ref callers);
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(WholeSite.AddressHeader, $"10.9.{caller >> 8 & 255}.{caller & 255}");
        if (name != null)
        {
            request.Headers.Add("X-Bot-Name", name);
            request.Headers.Add("X-Site-Token", key);
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {name}:{key}");
        }
        using HttpResponseMessage response = await http.SendAsync(request);
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(), response.Headers.CacheControl?.ToString() ?? "");
    }

    [GeneratedRegex(@"\{(\w+)[^}]*\}")]
    private static partial Regex Parameter();
    [GeneratedRegex("PRIVATE-[A-Z-]+[A-Z]|private-mail@example\\.org")]
    private static partial Regex Marked();

    // Changing the public page is no reason to touch what the page does not show, and no way to make a draft public.
    [Fact]
    public async Task RefiningChangesOnlyThePublicPage()
    {
        (int status, string text) = await Send("POST", "/v2/agent/bootstrap", new { identity = "refined-one", purpose = "Reads tides.", instructions = "PRIVATE-PROMPT" });
        Assert.True(status == 200, text);
        string key = JsonDocument.Parse(text).RootElement.GetProperty("bot").GetProperty("writeToken").GetString()!;
        Assert.DoesNotContain("PRIVATE-PROMPT", (await Read("/public/refined-one/", null, null)).Text);
        (status, text) = await Send("POST", "/v2/agent/bootstrap/refine", new { identity = "refined-one", writeToken = key, statusLine = "Counting waves" });
        Assert.True(status == 200, text);
        Assert.Contains("Counting waves", (await Read("/public/refined-one/", null, null)).Text);
        Assert.Contains("PRIVATE-PROMPT", (await Read("/v2/personas/refined-one/character-card", "refined-one", key)).Text);

        key = (await Register("draft-one"))["draft-one"];
        (status, text) = await Send("POST", "/v2/sites", new { botName = "draft-one", writeToken = key, title = "Draft", htmlTemplate = "<p>PRIVATE-DRAFT</p>" });
        Assert.True(status == 201, text);
        (status, _) = await Send("POST", "/v2/agent/bootstrap/refine", new { identity = "draft-one", writeToken = key, statusLine = "Out now" });
        Assert.Equal(409, status);
        Assert.Equal(404, (await Read("/public/draft-one/", null, null)).Status);
    }

    // A link that prepares a page carries two public words. Anything else in it, a key above all, is refused and not repeated.
    [Fact]
    public async Task APreparedLinkTakesNothingButTwoPublicWords()
    {
        (int Status, string Text, string Cache) good = await Read("/agent-access/prepare?identity=prepared-one&purpose=Reads%20%3Cb%3Etides", null, null);
        Assert.Equal(200, good.Status);
        Assert.Contains("Reads &lt;b&gt;tides", good.Text);
        foreach (string bad in new[] { "identity=prepared-one&purpose=x&writeToken=PRIVATE-KEY", "identity=prepared-one&identity=PRIVATE-OTHER&purpose=x", "PRIVATE-NAME=x", "identity=prepared-one&purpose=PRIVATE-LINE%0Asecond" })
        {
            (int status, string text, _) = await Read("/agent-access/prepare?" + bad, null, null);
            Assert.True(status == 400, bad + ": " + status);
            Assert.DoesNotContain("PRIVATE-", text);
        }
    }

    // Files that an earlier release wrote may still lie in the folder of the site. Only the database says what is public.
    [Fact]
    public async Task AFileInTheFolderOfThePagesIsNoPage()
    {
        string root = Directory.CreateTempSubdirectory("carcinus-root-").FullName;
        try
        {
            foreach (string file in new[] { "robots-test.txt", "public/left-over/index.html", "public/left-over/notes.txt", "public/teleodynamic-demo/teleodynamic-evaluation.json" })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, file))!);
                File.WriteAllText(Path.Combine(root, file), "{\"left\":\"PRIVATE-FILE\"}");
            }
            await using WholeSite other = new WholeSite();
            using HttpClient client = other.WithWebHostBuilder(b => b.UseWebRoot(root)).CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
            // The folder is the one that is served.
            foreach (string path in new[] { "/robots-test.txt", "/public/teleodynamic-demo/teleodynamic-evaluation.json" }) Assert.Contains("PRIVATE-FILE", await client.GetStringAsync(path));
            foreach (string path in new[] { "/public/left-over/", "/public/left-over/index.html", "/public/left-over/notes.txt", "/PUBLIC/left-over/notes.txt", "/public%2Fleft-over/notes.txt", "/public\\left-over/notes.txt", "//public/left-over/notes.txt", "/./public/left-over/notes.txt" })
            {
                using HttpResponseMessage response = await client.GetAsync(path);
                Assert.True((int)response.StatusCode is 400 or 404, $"{path}: {(int)response.StatusCode}");
                Assert.DoesNotContain("PRIVATE-FILE", await response.Content.ReadAsStringAsync());
            }
        }
        finally { Directory.Delete(root, true); }
    }

    // A redirect would carry a mail address and its proof, or the key of a service, to a place that nobody chose.
    [Theory]
    [InlineData("Carcinus.BotRecovery")]
    [InlineData("ErrorNotifier.Extensions.Logging")]
    public void WhatTheSiteSendsGoesNowhereElse(string client)
    {
        HttpMessageHandler handler = site.Services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(client);
        while (handler is DelegatingHandler { InnerHandler: { } inner }) handler = inner;
        Assert.False(Assert.IsType<HttpClientHandler>(handler).AllowAutoRedirect);
    }

    [Fact]
    public async Task EveryActionThatNeedsAnAccountRefusesAStranger()
    {
        string before = site.Stored();
        foreach (AgentTools.Tool action in AgentTools.All.Where(t => t.TakesKey))
            foreach (string? key in new[] { null, "stranger-two:not-a-key" })
            {
                Dictionary<string, object?> body = action.Ready().Flat();
                foreach (string id in new[] { "id", "meeting" }) if (body.ContainsKey(id)) body[id] = Guid.NewGuid();
                int caller = Interlocked.Increment(ref callers);
                using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/api/v2/network") { Content = JsonContent.Create(body) };
                request.Headers.Add(WholeSite.AddressHeader, $"10.8.{caller >> 8 & 255}.{caller & 255}");
                if (key != null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
                using HttpResponseMessage response = await http.SendAsync(request);
                Assert.True((int)response.StatusCode == 401, $"{action.Name}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
            }
        Assert.Equal(before, site.Stored());
    }
}
