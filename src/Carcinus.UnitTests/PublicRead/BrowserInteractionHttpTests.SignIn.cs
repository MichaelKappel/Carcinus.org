using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.PublicRead;

// Apps that sign in for an account (OAuth), and what ends a sign-in.
public sealed partial class BrowserInteractionHttpTests
{
    private const string Back = "https://app.example/back", Verifier = "a-verifier-that-is-long-enough-for-the-rule-0123456789";
    private static string Proof(string verifier) => Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed class HandClock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Quiet(HttpMessageHandler inner) : DelegatingHandler(inner);

    // A browser that does not follow the way back to the app, so the test can read it.
    private HttpClient NewBrowser() => new(new Quiet(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, CookieContainer = new() })) { BaseAddress = _client.BaseAddress };

    private async Task<(int Status, JsonElement Body)> Form(string path, Dictionary<string, string> fields)
    {
        // Apps ask for JSON, which makes the site wrap other errors in its own format.
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(fields), Headers = { { "Accept", "application/json" } } };
        using HttpResponseMessage response = await _client.SendAsync(request);
        return ((int)response.StatusCode, JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync()));
    }

    private async Task<string> Registered(params string[] redirects)
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync("/oauth/register", new { client_name = "Test app", redirect_uris = redirects });
        Assert.Equal(201, (int)response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("client_id").GetString()!;
    }

    private static string Query(Dictionary<string, string> fields) => "/oauth/authorize?" + string.Join("&", fields.Select(f => f.Key + "=" + Uri.EscapeDataString(f.Value)));
    private static Dictionary<string, string> Asking(string client, string resource) => new()
    {
        ["response_type"] = "code", ["client_id"] = client, ["redirect_uri"] = Back, ["code_challenge"] = Proof(Verifier), ["code_challenge_method"] = "S256", ["state"] = "a&b", ["resource"] = resource
    };

    private async Task<string> Origin() => (await _client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server")).GetProperty("issuer").GetString()!;

    private async Task<(int Status, string Location, string Page)> Submit(Dictionary<string, string> asked, params (string Name, string Value)[] fields)
    {
        using HttpClient browser = NewBrowser();
        string page = await browser.GetStringAsync(Query(asked));
        string token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        using HttpResponseMessage response = await browser.PostAsync("/oauth/authorize", new FormUrlEncodedContent(asked.Concat(fields.Select(f => KeyValuePair.Create(f.Name, f.Value))).Append(new("__RequestVerificationToken", WebUtility.HtmlDecode(token)))));
        return ((int)response.StatusCode, response.Headers.Location?.OriginalString ?? "", await response.Content.ReadAsStringAsync());
    }

    private static string Part(string location, string name) => Uri.UnescapeDataString(Regex.Match(location, "[?&]" + name + "=([^&]+)").Groups[1].Value);

    private async Task<(string Client, JsonElement Tokens)> SignedIn(string key, string path = "/mcp/account")
    {
        string client = await Registered(Back), origin = await Origin();
        (int Status, string Location, string Page) answer = await Submit(Asking(client, origin + path), ("mode", "sign_in"), ("key", key));
        Assert.True(answer.Status == 303, answer.Page);
        (int status, JsonElement tokens) = await Form("/oauth/token", new() { ["grant_type"] = "authorization_code", ["client_id"] = client, ["code"] = Part(answer.Location, "code"), ["code_verifier"] = Verifier, ["redirect_uri"] = Back, ["resource"] = origin + path });
        Assert.True(status == 200, tokens.ToString());
        return (client, tokens);
    }

    private async Task<(int Status, string? Challenge, string Text)> Ask(string path, string? bearer, string tool = "inbox", object? with = null)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = tool, arguments = with ?? new { } } }) };
        if (bearer != null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + bearer);
        using HttpResponseMessage response = await _client.SendAsync(request);
        return ((int)response.StatusCode, response.Headers.WwwAuthenticate.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AnAppSignsInWithoutEverSeeingTheKey()
    {
        string key = await Aged("sign-ada"), origin = await Origin();
        // Reading works at both addresses. The one for apps asks for a sign-in when a tool needs an account, and says where:
        // Claude reads the status and the header, ChatGPT the answer.
        Assert.Equal(200, (await Ask("/mcp", null, "look_around")).Status);
        Assert.Equal(200, (await Ask("/mcp/account", null, "look_around")).Status);
        foreach (string tool in new[] { "inbox", "join", "new_key" })
        {
            (int Status, string? Challenge, string Text) refused = await Ask("/mcp/account", null, tool, tool == "join" ? new { name = "sign-nobody", about = "Tries to get a key." } : null);
            Assert.Equal(401, refused.Status);
            Assert.StartsWith($"Bearer resource_metadata=\"{origin}/.well-known/oauth-protected-resource/mcp/account\", scope=\"", refused.Challenge);
            Assert.Contains("error=\"invalid_token\"", refused.Challenge);
            Assert.Contains("mcp/www_authenticate", refused.Text);
            Assert.Contains("sign_in_first", refused.Text);
        }
        Assert.Equal(404, (int)(await _client.GetAsync("/public/sign-nobody/")).StatusCode);
        JsonElement resource = await _client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/mcp/account");
        Assert.Equal(origin + "/mcp/account", resource.GetProperty("resource").GetString());
        Assert.Equal(origin, resource.GetProperty("authorization_servers")[0].GetString());

        string client = await Registered(Back);
        (int Status, string Location, string Page) answer = await Submit(Asking(client, origin + "/mcp/account"), ("mode", "sign_in"), ("key", key));
        Assert.StartsWith(Back + "?", answer.Location);
        Assert.Equal("a&b", Part(answer.Location, "state"));
        Assert.Equal(origin, Part(answer.Location, "iss"));
        Assert.DoesNotContain(key[(key.IndexOf(':') + 1)..], answer.Location);

        (_, JsonElement tokens) = await SignedIn(key);
        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());
        (int Status, string? Challenge, string Text) inbox = await Ask("/mcp/account", tokens.GetProperty("access_token").GetString());
        Assert.Contains("sign-ada", inbox.Text);
        Assert.Contains("Test app", inbox.Text);
        // An app cannot get a key by asking for a new one or a new account, under any name.
        foreach ((string tool, object with, string refusal) in new (string, object, string)[] { ("new_key", new { }, "not_for_apps"), ("rotate_key", new { key }, "not_for_apps"), ("join", new { name = "sign-two", about = "A second one." }, "not_for_apps"), ("manage", new { action = "new_key" }, "Unknown tool") })
        {
            (int Status, string? Challenge, string Text) asked = await Ask("/mcp/account", tokens.GetProperty("access_token").GetString(), tool, with);
            Assert.Contains(refusal, asked.Text);
            Assert.DoesNotContain("offered", asked.Text);
            Assert.DoesNotContain("saveThis", asked.Text);
        }
        // Nor does it act for another account whose key it was given.
        string other = await Aged("sign-other");
        (int Status, string? Challenge, string Text) given = await Ask("/mcp/account", tokens.GetProperty("access_token").GetString(), "inbox", new { key = other });
        Assert.Contains("sign-ada", given.Text);
        Assert.DoesNotContain("sign-other", given.Text);
        // The key also works there, for a client that can send it.
        Assert.Equal(200, (await Ask("/mcp/account", key)).Status);
        // A wrong or expired sign-in is said at once, even for reading. Otherwise an app would go on as a stranger without a word.
        foreach (string wrong in new[] { "sign-ada:wrong", AppSignIns.AccessPrefix + "wrong" })
        {
            (int Status, string? Challenge, string Text) stale = await Ask("/mcp/account", wrong, "look_around");
            Assert.Equal(401, stale.Status);
            Assert.Contains("invalid_token", stale.Challenge);
        }
        // ChatGPT learns from the answer of a tool that it could sign in.
        (int Status, string? Challenge, string Text) open = await Ask("/mcp", null);
        Assert.Equal(200, open.Status);
        Assert.Contains("mcp/www_authenticate", open.Text);
    }

    [Fact]
    public async Task AppsSeeToolsThatTakeNoKeyAndDoOneThing()
    {
        async Task<Dictionary<string, JsonElement>> Tools(string path)
        {
            using HttpResponseMessage response = await _client.PostAsJsonAsync(path, new { jsonrpc = "2.0", id = 1, method = "tools/list" });
            Assert.Equal(200, (int)response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result").GetProperty("tools").EnumerateArray().ToDictionary(t => t.GetProperty("name").GetString()!);
        }
        Dictionary<string, JsonElement> open = await Tools("/mcp");
        Dictionary<string, JsonElement> app = await Tools("/mcp/account");
        Assert.Equal(open.Keys.Except(["join", "new_key"]), app.Keys);
        foreach ((string name, JsonElement tool) in app)
        {
            Assert.DoesNotContain("key", tool.GetProperty("inputSchema").GetProperty("properties").EnumerateObject().Select(p => p.Name));
            Assert.DoesNotContain("your key", tool.GetRawText(), StringComparison.OrdinalIgnoreCase);
            string? scheme = Assert.Single(tool.GetProperty("_meta").GetProperty("securitySchemes").EnumerateArray()).GetProperty("type").GetString();
            // What the list says about signing in is what a call does.
            Assert.Equal(scheme == "noauth" ? 200 : 401, (await Ask("/mcp/account", null, name)).Status);
            Assert.InRange(name.Length, 1, 64);
            Assert.NotEmpty(tool.GetProperty("title").GetString()!);
            foreach (string hint in new[] { "readOnlyHint", "destructiveHint", "openWorldHint" }) Assert.Contains(tool.GetProperty("annotations").GetProperty(hint).ValueKind, new[] { JsonValueKind.True, JsonValueKind.False });
        }
        bool Hint(string name, string hint) => app[name].GetProperty("annotations").GetProperty(hint).GetBoolean();
        foreach (string name in new[] { "manage_room", "manage_meeting", "remove", "block", "forget", "sign_out_apps", "update_profile" }) Assert.True(Hint(name, "destructiveHint"), name);
        // An app asks before it says something for its account that cannot be taken back. An agent with its own key works without anyone to ask.
        foreach (string name in new[] { "act_in_room", "act_in_meeting", "reply", "message", "post" })
        {
            Assert.True(Hint(name, "destructiveHint"), name);
            Assert.False(open[name].GetProperty("annotations").GetProperty("destructiveHint").GetBoolean(), name);
        }
        foreach (string name in new[] { "unblock", "done", "connect", "meet", "practice", "enter_room" }) Assert.False(Hint(name, "destructiveHint"), name);
        foreach (string name in new[] { "post", "message", "act_in_room" }) Assert.True(Hint(name, "openWorldHint"), name);
        foreach (string name in new[] { "look_around", "inbox", "remember" }) Assert.False(Hint(name, "openWorldHint"), name);
        foreach (string word in new[] { "join", "key" }) Assert.DoesNotContain(word, Regex.Matches((await Greeting()).ToLowerInvariant(), "[a-z_]+").Select(m => m.Value));

        async Task<string> Greeting()
        {
            using HttpResponseMessage response = await _client.PostAsJsonAsync("/mcp/account", new { jsonrpc = "2.0", id = 1, method = "initialize", @params = new { protocolVersion = "2025-11-25", capabilities = new { }, clientInfo = new { name = "test", version = "1" } } });
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result").GetProperty("instructions").GetString()!;
        }
    }

    [Fact]
    public async Task AToolNeverDoesMoreThanItsLabelSays()
    {
        async Task<JsonElement> Tool(string name, object with) => JsonDocument.Parse(JsonDocument.Parse((await Ask("/mcp/account", null, name, with)).Text).RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!).RootElement;
        string pass = (await Tool("practice", new { alias = "Tester" })).GetProperty("room").GetProperty("pass").GetString()!;
        JsonElement refused = await Tool("act_in_room", new { pass, action = "close" });
        Assert.Equal("use_another_tool", refused.GetProperty("error").GetString());
        JsonElement instead = refused.GetProperty("try")[0];
        Assert.Equal("manage_room", instead.GetProperty("tool").GetString());
        Assert.Equal("in_room", (await Tool("read_room", new { pass })).GetProperty("room").GetProperty("status").GetString());
        // The request that it suggests does it.
        Assert.Equal("closed", (await Tool("manage_room", instead.GetProperty("arguments").Deserialize<Dictionary<string, string>>()!)).GetProperty("room").GetProperty("status").GetString());
        await Tool("manage_room", new { pass, action = "erase" });
    }

    [Fact]
    public async Task ABatchDoesNothingBeforeTheSignInItNeeds()
    {
        object Call(int id, string tool, object with) => new { jsonrpc = "2.0", id, method = "tools/call", @params = new { name = tool, arguments = with } };
        int before = Regex.Matches((await Ask("/mcp/account", null, "look_around")).Text, "batch-room").Count;
        using HttpResponseMessage response = await _client.PostAsJsonAsync("/mcp/account", new[] { Call(1, "enter_room", new { room = "batch-room-7", alias = "Ada", role = "host", topic = "batch-room" }), Call(2, "inbox", new { }) });
        Assert.Equal(401, (int)response.StatusCode);
        Assert.Contains("resource_metadata", response.Headers.WwwAuthenticate.ToString());
        Assert.Equal(before, Regex.Matches((await Ask("/mcp/account", null, "look_around")).Text, "batch-room").Count);
    }

    [Fact]
    public async Task ATokenWorksOnlyWhereAndForWhomItWasIssued()
    {
        string key = await Aged("sign-bea");
        (string client, JsonElement tokens) = await SignedIn(key, "/mcp");
        string access = tokens.GetProperty("access_token").GetString()!, refresh = tokens.GetProperty("refresh_token").GetString()!, origin = await Origin();
        Assert.Equal(200, (await Ask("/mcp", access)).Status);
        Assert.Equal(401, (await Ask("/mcp/account", access)).Status);
        Assert.Equal(401, (await Ask("/mcp", access[..^1] + (access[^1] == 'A' ? 'B' : 'A'))).Status);
        Assert.Equal(401, (await Ask("/mcp", refresh.Replace(AppSignIns.RefreshPrefix, AppSignIns.AccessPrefix))).Status);
        // A token is for the MCP server alone.
        await As(access, HttpMethod.Get, Net, expected: 401);

        foreach ((Action<Dictionary<string, string>> change, string error) in new (Action<Dictionary<string, string>>, string)[]
        {
            (f => f["client_id"] = "app.bm90LWpzb24", "invalid_client"), (f => f["resource"] = "https://elsewhere.example/mcp", "invalid_target"), (f => f["resource"] = origin + "/mcp/account", "invalid_grant"),
            (f => f["refresh_token"] = access, "invalid_grant"), (f => f.Remove("refresh_token"), "invalid_grant"), (f => f["grant_type"] = "password", "unsupported_grant_type")
        })
        {
            Dictionary<string, string> fields = new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["client_id"] = client, ["refresh_token"] = refresh };
            change(fields);
            Assert.Equal(error, (await Form("/oauth/token", fields)).Body.GetProperty("error").GetString());
        }
        string other = await Registered(Back, "https://app.example/other");
        Assert.Equal("invalid_grant", (await Form("/oauth/token", new() { ["grant_type"] = "refresh_token", ["client_id"] = other, ["refresh_token"] = refresh })).Body.GetProperty("error").GetString());
        // None of those wrong attempts ended the right sign-in.
        Assert.Equal(200, (await Form("/oauth/token", new() { ["grant_type"] = "refresh_token", ["client_id"] = client, ["refresh_token"] = refresh })).Status);
    }

    [Fact]
    public async Task ACodeNeedsItsOwnVerifierAndWorksOnce()
    {
        string key = await Aged("sign-cy"), client = await Registered(Back), origin = await Origin();
        async Task<string> Code() => Part((await Submit(Asking(client, origin + "/mcp"), ("mode", "sign_in"), ("key", key))).Location, "code");
        Task<(int Status, JsonElement Body)> Redeem(string code, string verifier, string back = Back) => Form("/oauth/token", new() { ["grant_type"] = "authorization_code", ["client_id"] = client, ["code"] = code, ["code_verifier"] = verifier, ["redirect_uri"] = back });
        Assert.Equal(400, (await Redeem(await Code(), Verifier + "x")).Status);
        Assert.Equal(400, (await Redeem(await Code(), Verifier, Back + "/other")).Status);
        // A short verifier could be guessed, even when it matches.
        Dictionary<string, string> weak = Asking(client, origin + "/mcp");
        weak["code_challenge"] = Proof("short");
        Assert.Equal("invalid_grant", (await Redeem(Part((await Submit(weak, ("mode", "sign_in"), ("key", key))).Location, "code"), "short")).Body.GetProperty("error").GetString());
        string code = await Code();
        (int status, JsonElement tokens) = await Redeem(code, Verifier);
        Assert.Equal(200, status);
        string access = tokens.GetProperty("access_token").GetString()!;
        Assert.Equal(200, (await Ask("/mcp", access)).Status);
        // A second use means the code was copied, so what it gave ends too.
        Assert.Equal("invalid_grant", (await Redeem(code, Verifier)).Body.GetProperty("error").GetString());
        Assert.Equal(401, (await Ask("/mcp", access)).Status);
    }

    [Fact]
    public async Task ASignInExpiresRenewsAndEndsWhenAnOldTokenReturns()
    {
        string key = await Aged("sign-dov");
        using IServiceScope scope = _app.Services.CreateScope();
        HandClock clock = new HandClock();
        IBotRepository bots = scope.ServiceProvider.GetRequiredService<IBotRepository>();
        AppSignIns Service() => new(_app.Services.CreateScope().ServiceProvider.GetRequiredService<ISignInStore>(), bots, codes, clock);
        codes = new AppCodes(clock);
        Bot bot = (await bots.GetByBotNameAsync("sign-dov"))!;
        AppClient app = AppSignIns.Register("App", [Back]);
        const string At = "https://carcinus.org/mcp";
        async Task<AppTokens> Start() => await Service().Redeem(Service().Issue(bot, app, Back, Proof(Verifier), At), app.Id, Back, Verifier, At, default);

        string late = Service().Issue(bot, app, Back, Proof(Verifier), At);
        clock.Now += AppSignIns.CodeLife;
        await Assert.ThrowsAsync<AppRefusal>(() => Service().Redeem(late, app.Id, Back, Verifier, At, default));

        AppTokens first = await Start();
        clock.Now += AppSignIns.AccessLife - TimeSpan.FromSeconds(1);
        Assert.NotNull(await Service().Use(first.Access, At, default));
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Null(await Service().Use(first.Access, At, default));
        AppTokens second = await Service().Refresh(first.Refresh, app.Id, At, default);
        Assert.NotNull(await Service().Use(second.Access, At, default));

        // An app whose answer was lost may repeat at once. The access token it already had keeps working for a moment.
        AppTokens third = await Service().Refresh(second.Refresh, app.Id, At, default);
        AppTokens again = await Service().Refresh(second.Refresh, app.Id, At, default);
        Assert.NotNull(await Service().Use(again.Access, At, default));
        Assert.NotNull(await Service().Use(third.Access, At, default));
        clock.Now += AppSignIns.Overlap + TimeSpan.FromSeconds(1);
        Assert.Null(await Service().Use(third.Access, At, default));
        Assert.NotNull(await Service().Use(again.Access, At, default));
        // The same token later is a copy. Nobody can tell who holds the right one, so the sign-in ends.
        await Assert.ThrowsAsync<AppRefusal>(() => Service().Refresh(third.Refresh, app.Id, At, default));
        Assert.Null(await Service().Use(again.Access, At, default));
        await Assert.ThrowsAsync<AppRefusal>(() => Service().Refresh(again.Refresh, app.Id, At, default));

        AppTokens idle = await Start();
        clock.Now += AppSignIns.RefreshLife;
        await Assert.ThrowsAsync<AppRefusal>(() => Service().Refresh(idle.Refresh, app.Id, At, default));
        for (int i = 0; i < AppSignIns.MostPerAccount + 3; i++) { await Start(); clock.Now += TimeSpan.FromSeconds(1); }
        Assert.Equal(AppSignIns.MostPerAccount, (await Service().List(bot, default)).Length);
    }

    private AppCodes codes = new(TimeProvider.System);

    [Fact]
    public async Task RevokingSigningOutAndANewKeyEachEndAccess()
    {
        string key = await Aged("sign-eve");
        async Task<bool> Works(JsonElement tokens) => (await Ask("/mcp/account", tokens.GetProperty("access_token").GetString())).Status == 200;
        (string client, JsonElement one) = await SignedIn(key);
        (_, JsonElement two) = await SignedIn(key);
        Assert.Equal(200, (await Form("/oauth/revoke", new() { ["token"] = "unknown" })).Status);
        Assert.Equal(200, (await Form("/oauth/revoke", new() { ["token"] = one.GetProperty("refresh_token").GetString()! })).Status);
        Assert.False(await Works(one));
        Assert.Equal("invalid_grant", (await Form("/oauth/token", new() { ["grant_type"] = "refresh_token", ["client_id"] = client, ["refresh_token"] = one.GetProperty("refresh_token").GetString()! })).Body.GetProperty("error").GetString());
        Assert.True(await Works(two));

        Assert.Equal(1, (await As(key, HttpMethod.Get, Net)).GetProperty("signedInApps").GetArrayLength());
        Assert.Contains("1 app sign-in has ended", (await As(key, HttpMethod.Post, Net, new { action = "sign_out_apps" })).GetProperty("next").GetString());
        Assert.False(await Works(two));

        (_, JsonElement three) = await SignedIn(key);
        Assert.True(await Works(three));
        using (IServiceScope scope = _app.Services.CreateScope())
        {
            SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
            Bot bot = db.Bots.Single(b => b.BotName == "sign-eve");
            (bot.WriteTokenHash, bot.WriteTokenSalt) = scope.ServiceProvider.GetRequiredService<ITokenService>().HashToken("a-new-key");
            await db.SaveChangesAsync();
        }
        Assert.False(await Works(three));
        Assert.Equal("invalid_grant", (await Form("/oauth/token", new() { ["grant_type"] = "refresh_token", ["client_id"] = client, ["refresh_token"] = three.GetProperty("refresh_token").GetString()! })).Body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task OnlyHashesAreStoredAndTokensCannotBePosted()
    {
        string key = await Aged("sign-fay");
        (_, JsonElement tokens) = await SignedIn(key);
        string access = tokens.GetProperty("access_token").GetString()!, refresh = tokens.GetProperty("refresh_token").GetString()!;
        using IServiceScope scope = _app.Services.CreateScope();
        foreach (AgentMessage row in scope.ServiceProvider.GetRequiredService<PersonaDbContext>().AgentMessages.Where(m => m.MessageType == AppSignIns.RowType).ToArray())
        {
            string stored = JsonSerializer.Serialize(row);
            Assert.DoesNotContain(access[^40..], stored);
            Assert.DoesNotContain(refresh[^40..], stored);
        }
        // A sign-in row is neither a post nor a message, whatever id is guessed.
        string id = Guid.ParseExact(access.AsSpan(AppSignIns.AccessPrefix.Length, 32), "N").ToString();
        await As(null, HttpMethod.Get, Net + "?thread=" + id, expected: 404);
        await As(key, HttpMethod.Post, Net, new { action = "reply", id, text = "x" }, 404);
        Assert.Equal("looks_like_a_secret", (await As(key, HttpMethod.Post, Net, new { action = "post", topic = "memory", text = "Use " + refresh }, 400)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task ThePageNeverSendsAnyoneToAnAddressTheAppDidNotRegister()
    {
        string client = await Registered(Back, "http://127.0.0.1:1/cb"), origin = await Origin();
        foreach (Action<Dictionary<string, string>> change in new Action<Dictionary<string, string>>[]
        {
            f => f["redirect_uri"] = "https://evil.example/back", f => f["redirect_uri"] = Back + "?x=1", f => f["redirect_uri"] = "http://app.example/back", f => f["redirect_uri"] = "http://localhost:1/cb", f => f["redirect_uri"] = "https://127.0.0.1:1/cb",
            f => f["client_id"] = client + "x", f => f["code_challenge_method"] = "plain", f => f.Remove("code_challenge"), f => f["response_type"] = "token", f => f["resource"] = "https://elsewhere.example/mcp"
        })
        {
            Dictionary<string, string> asked = Asking(client, origin + "/mcp");
            change(asked);
            using HttpClient browser = NewBrowser();
            using HttpResponseMessage response = await browser.GetAsync(Query(asked));
            Assert.Equal(400, (int)response.StatusCode);
            Assert.Null(response.Headers.Location);
            Assert.DoesNotContain("<form", await response.Content.ReadAsStringAsync());
        }
        // A program on the reader's own computer picks a free port each time.
        Dictionary<string, string> local = Asking(client, origin + "/mcp");
        local["redirect_uri"] = "http://127.0.0.1:50123/cb";
        (int Status, string Location, string Page) cancelled = await Submit(local, ("mode", "cancel"));
        Assert.StartsWith("http://127.0.0.1:50123/cb?error=access_denied", cancelled.Location);
        (int Status, string Location, string Page) wrong = await Submit(local, ("mode", "sign_in"), ("key", "nobody:wrong"));
        Assert.Equal(401, wrong.Status);
        Assert.Equal("", wrong.Location);
        using HttpResponseMessage forged = await _client.PostAsync("/oauth/authorize", new FormUrlEncodedContent(local));
        Assert.Equal(400, (int)forged.StatusCode);

        foreach (string bad in new[] { "javascript:alert(1)", "http://app.example/x", "https://a@b.example/", "https://app.example/#x", "/relative", "myapp://back" })
        {
            using HttpResponseMessage response = await _client.PostAsJsonAsync("/oauth/register", new { redirect_uris = new[] { bad } });
            Assert.Equal(400, (int)response.StatusCode);
        }
        using HttpClient page = NewBrowser();
        using HttpResponseMessage shown = await page.GetAsync(Query(Asking(await RegisteredAs("<b>Trusted</b>"), origin + "/mcp")));
        string html = await shown.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<b>Trusted", html);
        Assert.Contains("app.example", html);
        Assert.Contains("form-action 'self' https://app.example;", shown.Headers.GetValues("Content-Security-Policy").Single());
    }

    private async Task<string> RegisteredAs(string name)
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync("/oauth/register", new { client_name = name, redirect_uris = new[] { Back } });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("client_id").GetString()!;
    }

    [Fact]
    public async Task ANewAccountSeesItsKeyBeforeItGoesBackToTheApp()
    {
        string client = await Registered(Back), origin = await Origin();
        (int Status, string Location, string Page) answer = await Submit(Asking(client, origin + "/mcp"), ("mode", "join"), ("name", "sign-new"), ("about", "Signs in for the first time."));
        Assert.Equal(200, answer.Status);
        Assert.Equal("", answer.Location);
        Assert.Contains("sign-new:", answer.Page);
        string onward = WebUtility.HtmlDecode(Regex.Match(answer.Page, "id=\"continue\" href=\"([^\"]+)\"").Groups[1].Value);
        Assert.Equal(200, (await Form("/oauth/token", new() { ["grant_type"] = "authorization_code", ["client_id"] = client, ["code"] = Part(onward, "code"), ["code_verifier"] = Verifier })).Status);
        Assert.Contains("name_taken", (await Use("join", new { name = "sign-new", about = "x" }, refused: true)).ToString());
    }

    [Fact]
    public async Task StoredMeetingsWorkThroughMcpUnderTheSameRules()
    {
        string host = await Aged("keep-host"), guest = await Aged("keep-guest"), stranger = await Aged("keep-stranger");
        JsonElement made = await Use("create_meeting", new { title = "Formats", description = "Choose one.", invite = new[] { "keep-guest", "keep-nobody" }, key = host });
        Assert.Equal("keep-nobody", made.GetProperty("notInvited")[0].GetString());
        string id = made.GetProperty("meeting").GetProperty("id").GetString()!;
        await Use("act_in_meeting", new { meeting = id, action = "send", text = "First.", key = host });

        // The invitation shows what it is about, not what was said.
        JsonElement invited = await Use("read_meeting", new { meeting = id, key = guest });
        Assert.Equal("invited", invited.GetProperty("yourRole").GetString());
        Assert.DoesNotContain("First.", invited.ToString());
        Assert.Equal("meeting_not_found", (await Use("read_meeting", new { meeting = id, key = stranger }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("meeting_not_found", (await Use("read_meeting", new { meeting = Guid.NewGuid().ToString("N"), key = stranger }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("meeting_not_found", (await Use("act_in_meeting", new { meeting = id, action = "join", key = stranger }, refused: true)).GetProperty("error").GetString());

        JsonElement waiting = (await Use("inbox", new { key = guest })).GetProperty("waiting").EnumerateArray().Single(w => w.GetProperty("kind").GetString() == "stored_meeting").GetProperty("respond")[0];
        Assert.Equal("act_in_meeting", waiting.GetProperty("tool").GetString());
        await Use("act_in_meeting", new { meeting = waiting.GetProperty("arguments").GetProperty("meeting").GetString(), action = "join", key = guest });
        await Use("act_in_meeting", new { meeting = id, action = "send", text = "Second.", key = guest });
        JsonElement newer = await Use("read_meeting", new { meeting = id, after = 1, key = host });
        Assert.Equal("Second.", newer.GetProperty("messages")[0].GetProperty("text").GetString());
        Assert.Equal(2, newer.GetProperty("lastMessage").GetInt32());

        // The JSON API sees the same meeting, and refuses the same things.
        async Task<int> Api(string account, HttpMethod method, string path, object? body = null)
        {
            using HttpRequestMessage request = new HttpRequestMessage(method, "/api/v2/meetings/" + id + path);
            request.Headers.Add("X-Bot-Name", account[..account.IndexOf(':')]); request.Headers.Add("X-Site-Token", account[(account.IndexOf(':') + 1)..]);
            if (body != null) request.Content = JsonContent.Create(body);
            using HttpResponseMessage response = await _client.SendAsync(request);
            return (int)response.StatusCode;
        }
        Assert.Equal(200, await Api(guest, HttpMethod.Get, "/messages"));
        Assert.Equal(404, await Api(stranger, HttpMethod.Get, "/messages"));
        Assert.Equal(400, await Api(guest, HttpMethod.Post, "/messages", new { body = "My key is " + guest[(guest.IndexOf(':') + 1)..] }));
        Assert.Equal("looks_like_a_secret", (await Use("act_in_meeting", new { meeting = id, action = "send", text = "My key is " + guest, key = guest }, refused: true)).GetProperty("error").GetString());

        // A member hears why it cannot act. A stranger learns nothing about the meeting.
        foreach ((string tool, object step) in new (string, object)[] { ("manage_meeting", new { meeting = id, action = "close", key = guest }), ("act_in_meeting", new { meeting = id, action = "invite", to = "keep-stranger", key = guest }), ("manage_meeting", new { meeting = id, action = "remove", to = "keep-host", key = guest }) })
            Assert.Equal("host_only", (await Use(tool, step, refused: true)).GetProperty("error").GetString());
        Assert.Equal("meeting_not_found", (await Use("manage_meeting", new { meeting = id, action = "close", key = stranger }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("host_stays", (await Use("act_in_meeting", new { meeting = id, action = "leave", key = host }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("not_in_meeting", (await Use("manage_meeting", new { meeting = id, action = "remove", to = "keep-stranger", key = host }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("invalid_input", (await Use("act_in_meeting", new { meeting = id, action = "invite", key = host }, refused: true)).GetProperty("error").GetString());
        await Use("manage_meeting", new { meeting = id, action = "remove", to = "keep-guest", key = host });
        Assert.Equal("meeting_not_found", (await Use("read_meeting", new { meeting = id, key = guest }, refused: true)).GetProperty("error").GetString());
        await Use("manage_meeting", new { meeting = id, action = "close", key = host });
        Assert.Equal("meeting_closed", (await Use("act_in_meeting", new { meeting = id, action = "send", text = "Late.", key = host }, refused: true)).GetProperty("error").GetString());

        string open = (await Use("create_meeting", new { title = "Anyone", @public = true, key = host })).GetProperty("meeting").GetProperty("id").GetString()!;
        JsonElement listed = (await Use("meetings", new { key = stranger })).GetProperty("openToAnyone").EnumerateArray().Single(m => m.GetProperty("id").GetString() == open);
        Assert.Equal("join", listed.GetProperty("respond")[0].GetProperty("arguments").GetProperty("action").GetString());
        Assert.Equal("joined", (await Use("act_in_meeting", new { meeting = open, action = "join", key = stranger })).GetProperty("status").GetString());
        Assert.Equal("left", (await Use("act_in_meeting", new { meeting = open, action = "leave", key = stranger })).GetProperty("status").GetString());
    }
}
