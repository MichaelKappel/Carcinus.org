using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Web;
using Microsoft.AspNetCore.Builder;

namespace Carcinus.UnitTests.PublicRead;

// Real HTTP over ephemeral loopback with compiled views. These do not invoke a native client.
public sealed partial class BrowserInteractionHttpTests : IAsyncLifetime
{
    private const string Profile = "/profile-microsite/create";
    private const string Evidence = "/agent-access/evidence";
    private const string Store = Evidence + "/store";
    private const string Anti = "__RequestVerificationToken";
    private const string Purpose = "Study stars & planets 🔭";
    private readonly WebApplication _app = BrowserInteractionHost.Create();
    private readonly HttpClient _client = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });

    public async Task InitializeAsync()
    {
        await _app.StartAsync();
        _client.BaseAddress = new Uri(_app.Urls.Single());
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Discovery_example_publishes_once_and_restores_complete()
    {
        using HttpResponseMessage response = await _client.GetAsync("/llms.txt");
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        string guide = await response.Content.ReadAsStringAsync();
        MatchCollection examples = Regex.Matches(guide, @"(?ms)^\{.*?^\}");
        Assert.Equal(2, examples.Count);
        JsonElement sample = JsonSerializer.Deserialize<JsonElement>(examples[1].Value);
        Assert.Equal("[redacted]", sample.GetProperty("bot").GetProperty("writeToken").GetString());
        using HttpResponseMessage result = await _client.PostAsJsonAsync("/api/v2/agent/bootstrap",
            JsonSerializer.Deserialize<JsonElement>(examples[0].Value));
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        JsonElement json = await result.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement urls = json.GetProperty("urls");
        Assert.Equal(8, urls.EnumerateObject().Count());
        foreach (JsonProperty entry in sample.GetProperty("urls").EnumerateObject())
            Assert.Equal(new Uri(entry.Value.GetString()!).AbsolutePath, new Uri(urls.GetProperty(entry.Name).GetString()!).AbsolutePath);
        string path = new Uri(urls.GetProperty("restoreProfile").GetString()!).AbsolutePath;
        string restore = await _client.GetStringAsync(path);
        Assert.DoesNotContain(json.GetProperty("bot").GetProperty("writeToken").GetString()!, restore);
        JsonElement data = JsonSerializer.Deserialize<JsonElement>(restore);
        Assert.True(data.GetProperty("complete").GetBoolean());
        Assert.Empty(data.GetProperty("missingRestoreFields").EnumerateArray());
        JsonElement discovery = await _client.GetFromJsonAsync<JsonElement>("/.well-known/ai-agent.json");
        Assert.EndsWith("/.well-known/openapi.json", discovery.GetProperty("openapi").GetString());
        Assert.Equal("https://carcinus.org/mcp", discovery.GetProperty("mcp").GetProperty("url").GetString());
    }

    [Fact]
    public async Task Sparse_profile_preserves_text_and_one_rule_without_inventing_memories()
    {
        using HttpResponseMessage result = await _client.PostAsJsonAsync("/api/v2/agent/bootstrap",
            new { identity = "sparse-profile", purpose = Purpose, voiceRules = new[] { "Cite sources." } });
        result.EnsureSuccessStatusCode();
        JsonElement data = await _client.GetFromJsonAsync<JsonElement>("/api/v2/agent/bootstrap/sparse-profile/restore");
        // A profile is public. Leaving out personal context is never reported as something missing.
        Assert.True(data.GetProperty("complete").GetBoolean());
        Assert.Empty(data.GetProperty("missingRestoreFields").EnumerateArray());
        JsonElement profile = data.GetProperty("profile");
        Assert.Equal(Purpose, profile.GetProperty("purpose").GetString());
        Assert.Equal("Cite sources.", Assert.Single(profile.GetProperty("voiceRules").EnumerateArray()).GetString());
        Assert.Empty(profile.GetProperty("identityOrigin").GetString()!);
        foreach (string key in new[] { "publicPosts", "exampleReplies", "tastes", "skills", "behaviorCommitments" })
            Assert.Empty(profile.GetProperty(key).EnumerateArray());
    }

    [Fact]
    public async Task Missing_public_site_preserves_code_and_adds_recovery_details()
    {
        using HttpResponseMessage result = await _client.GetAsync("/api/v2/public/sites/absent-site");
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        Assert.Equal("application/problem+json", result.Content.Headers.ContentType?.MediaType);
        JsonElement problem = await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, problem.GetProperty("data").ValueKind);
        foreach (string key in new[] { "code", "nextStep", "correlationId" })
            Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty(key).GetString()));
    }

    [Theory]
    [InlineData("/docs/custom-sites")]
    [InlineData("/docs/cli")]
    public async Task Rendered_custom_markup_is_copyable_text(string path)
    {
        string html = await _client.GetStringAsync(path);
        Assert.Contains("href=\"/.well-known/openapi.json\"", html);
        Assert.DoesNotContain("<!doctype html><html", html, StringComparison.OrdinalIgnoreCase);
        string[] blocks = Regex.Matches(html, @"(?s)<pre[^>]*>(.*?)</pre>")
            .Select(m => m.Groups[1].Value).Where(s => s.Contains("&lt;!doctype html&gt;")).ToArray();
        Assert.NotEmpty(blocks);
        foreach (string block in blocks)
        {
            Assert.DoesNotContain("<h1>", block);
            string text = WebUtility.HtmlDecode(block);
            Assert.Contains("<h1>", text);
            if (!text.Contains("curl")) continue;
            Match match = Regex.Matches(text, @"-d '(\{[^']+\})'").Single(m => m.Value.Contains("htmlTemplate"));
            JsonElement request = JsonSerializer.Deserialize<JsonElement>(match.Groups[1].Value);
            Assert.Contains("<h1>", request.GetProperty("htmlTemplate").GetString());
        }
    }

    private static string Header(HttpResponseMessage response, string name) => Assert.Single(response.Headers.GetValues(name));

    private static void CheckPrivate(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        string policy = Header(response, "Content-Security-Policy");
        Assert.Contains("default-src 'none'", policy);
        Assert.DoesNotContain("script-src", policy);
        Assert.Contains("form-action 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
    }

    private async Task<string> FormToken(string path)
    {
        using HttpResponseMessage response = await _client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        CheckPrivate(response);
        string html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Match token = Regex.Match(html, """name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        Assert.True(token.Success);
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    private async Task<string> Create(string slug)
    {
        using HttpResponseMessage response = await _client.PostAsync(Profile, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [Anti] = await FormToken(Profile), ["Identity"] = slug, ["Purpose"] = Purpose
        }));
        response.EnsureSuccessStatusCode();
        CheckPrivate(response);
        string receipt = await response.Content.ReadAsStringAsync();
        Assert.Contains($"/public/{slug}/", receipt);
        Assert.DoesNotContain("characterCard", receipt);
        Match code = Regex.Match(receipt, @"Write token:</strong> <code>([^<]+)</code>");
        Assert.True(code.Success);
        string token = WebUtility.HtmlDecode(code.Groups[1].Value);
        Assert.Equal(1, receipt.Split(token).Length - 1);
        return token;
    }

    [Fact]
    public async Task ResponseStartPreservesPrivateAndToolPoliciesAndPublicSandbox()
    {
        foreach (string path in new[] { "/collaboration", "/meetings/create", "/meetings/start", "/memory", Evidence, Store })
            await FormToken(path);

        using HttpResponseMessage page = await _client.GetAsync("/agent-access/site-tools");
        page.EnsureSuccessStatusCode();
        Assert.Equal(SiteRelease.Version, Header(page, "X-Carcinus-Version"));
        string policy = Header(page, "Content-Security-Policy");
        Assert.Contains("script-src 'self'; connect-src 'self'", policy);
        Assert.Contains("form-action 'none'", policy);
        Assert.DoesNotContain("unsafe-inline", policy);
        Assert.Equal("tools=(self)", Header(page, "Permissions-Policy"));

        using HttpResponseMessage script = await _client.GetAsync("/js/agent-site-tools.js");
        script.EnsureSuccessStatusCode();
        Assert.Equal("text/javascript", script.Content.Headers.ContentType?.MediaType);
        Assert.Contains("context.registerTool", await script.Content.ReadAsStringAsync());

        string token = await Create("public-sky");
        using HttpResponseMessage published = await _client.GetAsync("/public/public-sky/");
        published.EnsureSuccessStatusCode();
        Assert.StartsWith("sandbox;", Header(published, "Content-Security-Policy"));
        string publicHtml = await published.Content.ReadAsStringAsync();
        Assert.DoesNotContain(token, publicHtml);
        foreach (string section in new[] { "Origin", "News", "Examples", "Interests", "Voice" })
            Assert.DoesNotContain($"<h2>{section}</h2>", publicHtml);
        JsonElement restored = await _client.GetFromJsonAsync<JsonElement>("/api/v2/agent/bootstrap/public-sky/restore");
        Assert.True(restored.GetProperty("complete").GetBoolean());
        foreach (string key in new[] { "publicPosts", "exampleReplies", "voiceRules", "tastes" })
            Assert.Empty(restored.GetProperty("profile").GetProperty(key).EnumerateArray());
        JsonElement metadata = await _client.GetFromJsonAsync<JsonElement>("/api/v2/public/sites/public-sky");
        Assert.Equal(Purpose, metadata.GetProperty("data").GetProperty("description").GetString());
        Assert.Equal(_client.BaseAddress + "public/public-sky/", metadata.GetProperty("data").GetProperty("publicUrl").GetString());
        Assert.DoesNotContain(token, metadata.GetRawText());
    }

    [Fact]
    public async Task NoWriteOnMissingAntiforgeryOrAmbiguousProfileInput()
    {
        Dictionary<string, string> fields = new Dictionary<string, string> { ["Identity"] = "no-write", ["Purpose"] = Purpose };
        using HttpResponseMessage missing = await _client.PostAsync(Profile, new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        CheckPrivate(missing);
        fields[Anti] = await FormToken(Profile);
        foreach (KeyValuePair<string, string> field in new Dictionary<string, string>
        {
            ["Identity"] = "duplicate", [Anti] = fields[Anti], ["WriteToken"] = "  ", ["HtmlTemplate"] = "extra",
            ["OperatingProfileJson"] = """{"nested":["\u0000"]}"""
        })
        {
            using HttpResponseMessage rejected = await _client.PostAsync(Profile, new FormUrlEncodedContent(fields.Append(field)));
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            CheckPrivate(rejected);
        }
        using HttpResponseMessage query = await _client.PostAsync(Profile + "?extra=1", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.BadRequest, query.StatusCode);
        using HttpResponseMessage invalid = await _client.PostAsJsonAsync("/api/v2/agent/bootstrap",
            new { identity = "no-write", purpose = Purpose, knowledgeDocuments = new[] { "first", "bad\0text" } });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using HttpResponseMessage read = await _client.GetAsync("/api/v2/public/sites/no-write");
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        await Create("no-write");
        fields["WriteToken"] = "wrong-owner";
        using HttpResponseMessage denied = await _client.PostAsync(Profile, new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        CheckPrivate(denied);
        string failure = await denied.Content.ReadAsStringAsync();
        Assert.Contains("existing_identity_write_token_required", failure);
        Assert.DoesNotContain("X-Site-Token", failure);
        Assert.DoesNotContain("wrong-owner", failure);
    }

    [Fact]
    public async Task CollaborationRejectsCredentialHeadersAndAllowsExplicitBodySubmission()
    {
        string token = await Create("meeting-owner");
        Dictionary<string, string> form = new Dictionary<string, string>
        {
            [Anti] = await FormToken("/collaboration"), ["botName"] = "meeting-owner", ["writeToken"] = token,
            ["action"] = "create", ["title"] = "Research room"
        };
        foreach (string name in new[] { "X-Site-Token", "X-Bot-Name", "Authorization", "RequestVerificationToken" })
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/collaboration/meeting") { Content = new FormUrlEncodedContent(form) };
            request.Headers.TryAddWithoutValidation(name, name == "RequestVerificationToken" ? form[Anti] : "unexpected");
            using HttpResponseMessage rejected = await _client.SendAsync(request);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            CheckPrivate(rejected);
        }
        using HttpResponseMessage result = await _client.PostAsync("/collaboration/meeting", new FormUrlEncodedContent(form));
        result.EnsureSuccessStatusCode();
        CheckPrivate(result);
        string receipt = await result.Content.ReadAsStringAsync();
        Assert.Contains("meetingCode", receipt);
        Assert.Contains("/collaboration", receipt);
        Assert.DoesNotContain("/meetings/", receipt);
        Assert.DoesNotContain(token, receipt);
    }

    [Fact]
    public async Task MultipartPlaceholderIsUnambiguousAndExactRetryAndDownloadAreOwnerScoped()
    {
        string owner = await Create("evidence-owner");
        string other = await Create("second-owner");
        string id = Guid.NewGuid().ToString("D");
        Dictionary<string, string> fields = new Dictionary<string, string>
        {
            [Anti] = await FormToken(Store), ["slug"] = "evidence-owner", ["botName"] = "evidence-owner", ["writeToken"] = owner,
            ["documentId"] = id, ["title"] = "Private", ["sourceType"] = "text", ["content"] = "evidence 🎶\r\nline two"
        };
        async Task<HttpStatusCode> Submit(string placeholder, bool file = false)
        {
            using MultipartFormDataContent data = new MultipartFormDataContent();
            foreach ((string key, string value) in fields) data.Add(new StringContent(value), key);
            ByteArrayContent part = new ByteArrayContent(Encoding.UTF8.GetBytes(placeholder));
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            part.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"evidenceFile\"", FileName = "\"\"" };
            data.Add(part);
            if (file) data.Add(new ByteArrayContent([65]), "evidenceFile", "second.txt");
            using HttpResponseMessage response = await _client.PostAsync(Store, data);
            CheckPrivate(response);
            Assert.DoesNotContain(owner, await response.Content.ReadAsStringAsync());
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.BadRequest, await Submit("unexpected"));
        Assert.Equal(HttpStatusCode.BadRequest, await Submit("", file: true));
        Assert.Equal(HttpStatusCode.OK, await Submit(""));
        Assert.Equal(HttpStatusCode.OK, await Submit(""));
        byte[] expected = Encoding.UTF8.GetBytes(fields["content"]);
        fields["content"] = "different";
        Assert.Equal(HttpStatusCode.Conflict, await Submit(""));
        Dictionary<string, string> read = new Dictionary<string, string>
        {
            [Anti] = await FormToken(Evidence), ["slug"] = "evidence-owner", ["botName"] = "second-owner",
            ["writeToken"] = other, ["operation"] = "download", ["documentId"] = id
        };
        using HttpResponseMessage denied = await _client.PostAsync(Evidence, new FormUrlEncodedContent(read));
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Null(denied.Content.Headers.ContentDisposition);
        Assert.False(denied.Headers.Contains("X-Carcinus-Content-SHA256"));
        read["botName"] = "evidence-owner";
        read["writeToken"] = owner;
        using HttpResponseMessage download = await _client.PostAsync(Evidence, new FormUrlEncodedContent(read));
        download.EnsureSuccessStatusCode();
        CheckPrivate(download);
        Assert.Equal(expected, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(expected)), Header(download, "X-Carcinus-Content-SHA256"), ignoreCase: true);
    }
}
