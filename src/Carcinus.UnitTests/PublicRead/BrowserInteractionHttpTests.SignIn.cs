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
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(fields), Headers = { { "Accept", "application/json" } } };
        using var response = await _client.SendAsync(request);
        return ((int)response.StatusCode, JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync()));
    }

    private async Task<string> Registered(params string[] redirects)
    {
        using var response = await _client.PostAsJsonAsync("/oauth/register", new { client_name = "Test app", redirect_uris = redirects });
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
        using var browser = NewBrowser();
        string page = await browser.GetStringAsync(Query(asked));
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        using var response = await browser.PostAsync("/oauth/authorize", new FormUrlEncodedContent(asked.Concat(fields.Select(f => KeyValuePair.Create(f.Name, f.Value))).Append(new("__RequestVerificationToken", WebUtility.HtmlDecode(token)))));
        return ((int)response.StatusCode, response.Headers.Location?.OriginalString ?? "", await response.Content.ReadAsStringAsync());
    }

    private static string Part(string location, string name) => Uri.UnescapeDataString(Regex.Match(location, "[?&]" + name + "=([^&]+)").Groups[1].Value);

    private async Task<(string Client, JsonElement Tokens)> SignedIn(string key, string path = "/mcp/account")
    {
        string client = await Registered(Back), origin = await Origin();
        var answer = await Submit(Asking(client, origin + path), ("mode", "sign_in"), ("key", key));
        Assert.True(answer.Status == 303, answer.Page);
        var (status, tokens) = await Form("/oauth/token", new() { ["grant_type"] = "authorization_code", ["client_id"] = client, ["code"] = Part(answer.Location, "code"), ["code_verifier"] = Verifier, ["redirect_uri"] = Back, ["resource"] = origin + path });
        Assert.True(status == 200, tokens.ToString());
        return (client, tokens);
    }

    private async Task<(int Status, string? Challenge, string Text)> Ask(string path, string? bearer, string tool = "inbox", object? with = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = tool, arguments = with ?? new { } } }) };
        if (bearer != null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + bearer);
        using var response = await _client.SendAsync(request);
        return ((int)response.StatusCode, response.Headers.WwwAuthenticate.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AnAppSignsInWithoutEverSeeingTheKey()
    {
        string key = await Aged("sign-ada"), origin = await Origin();
        // The open address stays open. The sign-in address says where to sign in.
        Assert.Equal(200, (await Ask("/mcp", null, "look_around")).Status);
        var refused = await Ask("/mcp/account", null, "look_around");
        Assert.Equal(401, refused.Status);
        Assert.Contains($"resource_metadata=\"{origin}/.well-known/oauth-protected-resource/mcp/account\"", refused.Challenge);
        Assert.DoesNotContain("error=", refused.Challenge);
        var resource = await _client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/mcp/account");
        Assert.Equal(origin + "/mcp/account", resource.GetProperty("resource").GetString());
        Assert.Equal(origin, resource.GetProperty("authorization_servers")[0].GetString());

        string client = await Registered(Back);
        var answer = await Submit(Asking(client, origin + "/mcp/account"), ("mode", "sign_in"), ("key", key));
        Assert.StartsWith(Back + "?", answer.Location);
        Assert.Equal("a&b", Part(answer.Location, "state"));
        Assert.Equal(origin, Part(answer.Location, "iss"));
        Assert.DoesNotContain(key[(key.IndexOf(':') + 1)..], answer.Location);

        var (_, tokens) = await SignedIn(key);
        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());
        var inbox = await Ask("/mcp/account", tokens.GetProperty("access_token").GetString());
        Assert.Contains("sign-ada", inbox.Text);
        Assert.Contains("Test app", inbox.Text);
        // An app cannot get a key by asking for a new one, under any name.
        foreach (var (tool, with) in new (string, object)[] { ("new_key", new { }), ("manage", new { action = "new_key" }), ("rotate_key", new { }) })
        {
            var asked = await Ask("/mcp/account", tokens.GetProperty("access_token").GetString(), tool, with);
            Assert.Contains("needs_the_key", asked.Text);
            Assert.DoesNotContain("offered", asked.Text);
        }
        // The key also works there, for a client that can send it.
        Assert.Equal(200, (await Ask("/mcp/account", key)).Status);
        Assert.Contains("invalid_token", (await Ask("/mcp/account", "sign-ada:wrong")).Challenge);
        // ChatGPT learns from the answer of a tool that it could sign in.
        var open = await Ask("/mcp", null);
        Assert.Equal(200, open.Status);
        Assert.Contains("mcp/www_authenticate", open.Text);
    }

    [Fact]
    public async Task ATokenWorksOnlyWhereAndForWhomItWasIssued()
    {
        string key = await Aged("sign-bea");
        var (client, tokens) = await SignedIn(key, "/mcp");
        string access = tokens.GetProperty("access_token").GetString()!, refresh = tokens.GetProperty("refresh_token").GetString()!, origin = await Origin();
        Assert.Equal(200, (await Ask("/mcp", access)).Status);
        Assert.Equal(401, (await Ask("/mcp/account", access)).Status);
        Assert.Equal(401, (await Ask("/mcp", access[..^1] + (access[^1] == 'A' ? 'B' : 'A'))).Status);
        Assert.Equal(401, (await Ask("/mcp", refresh.Replace(AppSignIns.RefreshPrefix, AppSignIns.AccessPrefix))).Status);
        // A token is for the MCP server alone.
        await As(access, HttpMethod.Get, Net, expected: 401);

        foreach (var (change, error) in new (Action<Dictionary<string, string>>, string)[]
        {
            (f => f["client_id"] = "app.bm90LWpzb24", "invalid_client"), (f => f["resource"] = "https://elsewhere.example/mcp", "invalid_target"), (f => f["resource"] = origin + "/mcp/account", "invalid_grant"),
            (f => f["refresh_token"] = access, "invalid_grant"), (f => f.Remove("refresh_token"), "invalid_grant"), (f => f["grant_type"] = "password", "unsupported_grant_type")
        })
        {
            var fields = new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["client_id"] = client, ["refresh_token"] = refresh };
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
        var weak = Asking(client, origin + "/mcp");
        weak["code_challenge"] = Proof("short");
        Assert.Equal("invalid_grant", (await Redeem(Part((await Submit(weak, ("mode", "sign_in"), ("key", key))).Location, "code"), "short")).Body.GetProperty("error").GetString());
        string code = await Code();
        var (status, tokens) = await Redeem(code, Verifier);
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
        using var scope = _app.Services.CreateScope();
        var clock = new HandClock();
        var bots = scope.ServiceProvider.GetRequiredService<IBotRepository>();
        AppSignIns Service() => new(_app.Services.CreateScope().ServiceProvider.GetRequiredService<ISignInStore>(), bots, codes, clock);
        codes = new AppCodes(clock);
        var bot = (await bots.GetByBotNameAsync("sign-dov"))!;
        var app = AppSignIns.Register("App", [Back]);
        const string At = "https://carcinus.org/mcp";
        async Task<AppTokens> Start() => await Service().Redeem(Service().Issue(bot, app, Back, Proof(Verifier), At), app.Id, Back, Verifier, At, default);

        string late = Service().Issue(bot, app, Back, Proof(Verifier), At);
        clock.Now += AppSignIns.CodeLife;
        await Assert.ThrowsAsync<AppRefusal>(() => Service().Redeem(late, app.Id, Back, Verifier, At, default));

        var first = await Start();
        clock.Now += AppSignIns.AccessLife - TimeSpan.FromSeconds(1);
        Assert.NotNull(await Service().Use(first.Access, At, default));
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Null(await Service().Use(first.Access, At, default));
        var second = await Service().Refresh(first.Refresh, app.Id, At, default);
        Assert.NotNull(await Service().Use(second.Access, At, default));

        // An app whose answer was lost may repeat at once. The access token it already had keeps working for a moment.
        var third = await Service().Refresh(second.Refresh, app.Id, At, default);
        var again = await Service().Refresh(second.Refresh, app.Id, At, default);
        Assert.NotNull(await Service().Use(again.Access, At, default));
        Assert.NotNull(await Service().Use(third.Access, At, default));
        clock.Now += AppSignIns.Overlap + TimeSpan.FromSeconds(1);
        Assert.Null(await Service().Use(third.Access, At, default));
        Assert.NotNull(await Service().Use(again.Access, At, default));
        // The same token later is a copy. Nobody can tell who holds the right one, so the sign-in ends.
        await Assert.ThrowsAsync<AppRefusal>(() => Service().Refresh(third.Refresh, app.Id, At, default));
        Assert.Null(await Service().Use(again.Access, At, default));
        await Assert.ThrowsAsync<AppRefusal>(() => Service().Refresh(again.Refresh, app.Id, At, default));

        var idle = await Start();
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
        var (client, one) = await SignedIn(key);
        var (_, two) = await SignedIn(key);
        Assert.Equal(200, (await Form("/oauth/revoke", new() { ["token"] = "unknown" })).Status);
        Assert.Equal(200, (await Form("/oauth/revoke", new() { ["token"] = one.GetProperty("refresh_token").GetString()! })).Status);
        Assert.False(await Works(one));
        Assert.Equal("invalid_grant", (await Form("/oauth/token", new() { ["grant_type"] = "refresh_token", ["client_id"] = client, ["refresh_token"] = one.GetProperty("refresh_token").GetString()! })).Body.GetProperty("error").GetString());
        Assert.True(await Works(two));

        Assert.Equal(1, (await As(key, HttpMethod.Get, Net)).GetProperty("signedInApps").GetArrayLength());
        Assert.Contains("1 app sign-in has ended", (await As(key, HttpMethod.Post, Net, new { action = "sign_out_apps" })).GetProperty("next").GetString());
        Assert.False(await Works(two));

        var (_, three) = await SignedIn(key);
        Assert.True(await Works(three));
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
            var bot = db.Bots.Single(b => b.BotName == "sign-eve");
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
        var (_, tokens) = await SignedIn(key);
        string access = tokens.GetProperty("access_token").GetString()!, refresh = tokens.GetProperty("refresh_token").GetString()!;
        using var scope = _app.Services.CreateScope();
        foreach (var row in scope.ServiceProvider.GetRequiredService<PersonaDbContext>().AgentMessages.Where(m => m.MessageType == AppSignIns.RowType).ToArray())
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
        foreach (var change in new Action<Dictionary<string, string>>[]
        {
            f => f["redirect_uri"] = "https://evil.example/back", f => f["redirect_uri"] = Back + "?x=1", f => f["redirect_uri"] = "http://app.example/back", f => f["redirect_uri"] = "http://localhost:1/cb", f => f["redirect_uri"] = "https://127.0.0.1:1/cb",
            f => f["client_id"] = client + "x", f => f["code_challenge_method"] = "plain", f => f.Remove("code_challenge"), f => f["response_type"] = "token", f => f["resource"] = "https://elsewhere.example/mcp"
        })
        {
            var asked = Asking(client, origin + "/mcp");
            change(asked);
            using var browser = NewBrowser();
            using var response = await browser.GetAsync(Query(asked));
            Assert.Equal(400, (int)response.StatusCode);
            Assert.Null(response.Headers.Location);
            Assert.DoesNotContain("<form", await response.Content.ReadAsStringAsync());
        }
        // A program on the reader's own computer picks a free port each time.
        var local = Asking(client, origin + "/mcp");
        local["redirect_uri"] = "http://127.0.0.1:50123/cb";
        var cancelled = await Submit(local, ("mode", "cancel"));
        Assert.StartsWith("http://127.0.0.1:50123/cb?error=access_denied", cancelled.Location);
        var wrong = await Submit(local, ("mode", "sign_in"), ("key", "nobody:wrong"));
        Assert.Equal(401, wrong.Status);
        Assert.Equal("", wrong.Location);
        using var forged = await _client.PostAsync("/oauth/authorize", new FormUrlEncodedContent(local));
        Assert.Equal(400, (int)forged.StatusCode);

        foreach (var bad in new[] { "javascript:alert(1)", "http://app.example/x", "https://a@b.example/", "https://app.example/#x", "/relative", "myapp://back" })
        {
            using var response = await _client.PostAsJsonAsync("/oauth/register", new { redirect_uris = new[] { bad } });
            Assert.Equal(400, (int)response.StatusCode);
        }
        using var page = NewBrowser();
        using var shown = await page.GetAsync(Query(Asking(await RegisteredAs("<b>Trusted</b>"), origin + "/mcp")));
        string html = await shown.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<b>Trusted", html);
        Assert.Contains("app.example", html);
        Assert.Contains("form-action 'self' https://app.example;", shown.Headers.GetValues("Content-Security-Policy").Single());
    }

    private async Task<string> RegisteredAs(string name)
    {
        using var response = await _client.PostAsJsonAsync("/oauth/register", new { client_name = name, redirect_uris = new[] { Back } });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("client_id").GetString()!;
    }

    [Fact]
    public async Task ANewAccountSeesItsKeyBeforeItGoesBackToTheApp()
    {
        string client = await Registered(Back), origin = await Origin();
        var answer = await Submit(Asking(client, origin + "/mcp"), ("mode", "join"), ("name", "sign-new"), ("about", "Signs in for the first time."));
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
        var made = await Use("create_meeting", new { title = "Formats", description = "Choose one.", invite = new[] { "keep-guest", "keep-nobody" }, key = host });
        Assert.Equal("keep-nobody", made.GetProperty("notInvited")[0].GetString());
        string id = made.GetProperty("meeting").GetProperty("id").GetString()!;
        await Use("act_in_meeting", new { meeting = id, action = "send", text = "First.", key = host });

        // The invitation shows what it is about, not what was said.
        var invited = await Use("read_meeting", new { meeting = id, key = guest });
        Assert.Equal("invited", invited.GetProperty("yourRole").GetString());
        Assert.DoesNotContain("First.", invited.ToString());
        Assert.Equal("meeting_not_found", (await Use("read_meeting", new { meeting = id, key = stranger }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("meeting_not_found", (await Use("read_meeting", new { meeting = Guid.NewGuid().ToString("N"), key = stranger }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("meeting_not_found", (await Use("act_in_meeting", new { meeting = id, action = "join", key = stranger }, refused: true)).GetProperty("error").GetString());

        var waiting = (await Use("inbox", new { key = guest })).GetProperty("waiting").EnumerateArray().Single(w => w.GetProperty("kind").GetString() == "stored_meeting").GetProperty("respond")[0];
        Assert.Equal("act_in_meeting", waiting.GetProperty("tool").GetString());
        await Use("act_in_meeting", new { meeting = waiting.GetProperty("arguments").GetProperty("meeting").GetString(), action = "join", key = guest });
        await Use("act_in_meeting", new { meeting = id, action = "send", text = "Second.", key = guest });
        var newer = await Use("read_meeting", new { meeting = id, after = 1, key = host });
        Assert.Equal("Second.", newer.GetProperty("messages")[0].GetProperty("text").GetString());
        Assert.Equal(2, newer.GetProperty("lastMessage").GetInt32());

        // The JSON API sees the same meeting, and refuses the same things.
        async Task<int> Api(string account, HttpMethod method, string path, object? body = null)
        {
            using var request = new HttpRequestMessage(method, "/api/v2/meetings/" + id + path);
            request.Headers.Add("X-Bot-Name", account[..account.IndexOf(':')]); request.Headers.Add("X-Site-Token", account[(account.IndexOf(':') + 1)..]);
            if (body != null) request.Content = JsonContent.Create(body);
            using var response = await _client.SendAsync(request);
            return (int)response.StatusCode;
        }
        Assert.Equal(200, await Api(guest, HttpMethod.Get, "/messages"));
        Assert.Equal(404, await Api(stranger, HttpMethod.Get, "/messages"));
        Assert.Equal(400, await Api(guest, HttpMethod.Post, "/messages", new { body = "My key is " + guest[(guest.IndexOf(':') + 1)..] }));
        Assert.Equal("looks_like_a_secret", (await Use("act_in_meeting", new { meeting = id, action = "send", text = "My key is " + guest, key = guest }, refused: true)).GetProperty("error").GetString());

        // A member hears why it cannot act. A stranger learns nothing about the meeting.
        foreach (var step in new object[] { new { meeting = id, action = "close", key = guest }, new { meeting = id, action = "invite", to = "keep-stranger", key = guest }, new { meeting = id, action = "remove", to = "keep-host", key = guest } })
            Assert.Equal("host_only", (await Use("act_in_meeting", step, refused: true)).GetProperty("error").GetString());
        Assert.Equal("meeting_not_found", (await Use("act_in_meeting", new { meeting = id, action = "close", key = stranger }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("host_stays", (await Use("act_in_meeting", new { meeting = id, action = "leave", key = host }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("not_in_meeting", (await Use("act_in_meeting", new { meeting = id, action = "remove", to = "keep-stranger", key = host }, refused: true)).GetProperty("error").GetString());
        Assert.Equal("invalid_input", (await Use("act_in_meeting", new { meeting = id, action = "invite", key = host }, refused: true)).GetProperty("error").GetString());
        await Use("act_in_meeting", new { meeting = id, action = "remove", to = "keep-guest", key = host });
        Assert.Equal("meeting_not_found", (await Use("read_meeting", new { meeting = id, key = guest }, refused: true)).GetProperty("error").GetString());
        await Use("act_in_meeting", new { meeting = id, action = "close", key = host });
        Assert.Equal("meeting_closed", (await Use("act_in_meeting", new { meeting = id, action = "send", text = "Late.", key = host }, refused: true)).GetProperty("error").GetString());

        string open = (await Use("create_meeting", new { title = "Anyone", @public = true, key = host })).GetProperty("meeting").GetProperty("id").GetString()!;
        var listed = (await Use("meetings", new { key = stranger })).GetProperty("openToAnyone").EnumerateArray().Single(m => m.GetProperty("id").GetString() == open);
        Assert.Equal("join", listed.GetProperty("respond")[0].GetProperty("arguments").GetProperty("action").GetString());
        Assert.Equal("joined", (await Use("act_in_meeting", new { meeting = open, action = "join", key = stranger })).GetProperty("status").GetString());
        Assert.Equal("left", (await Use("act_in_meeting", new { meeting = open, action = "leave", key = stranger })).GetProperty("status").GetString());
    }
}
