using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Carcinus.Web;

namespace Carcinus.UnitTests.PublicRead;

public sealed partial class BrowserInteractionHttpTests
{
    private const string Guide = "/agent-access/answers";
    private const string Run = Guide + "/run";
    private const string Sample = """
        {"protocolVersion":"1.0","threadId":"demo-thread","runId":"demo-run","messages":[{"id":"one","role":"user","content":"restore"}],
        "tools":[],"context":[],"state":{},"forwardedProps":{}}
        """;

    [Fact]
    public async Task SitemapUsesStablePublicDatesAndOmitsPrivateAndDuplicateRoutes()
    {
        string token = await Create("sitemap-sky");
        string robots = await _client.GetStringAsync("/robots.txt");
        Uri uri = _client.BaseAddress!;
        Assert.Contains($"Sitemap: {uri}sitemap.xml", robots);
        string xml = await _client.GetStringAsync("/sitemap.xml");
        Assert.Equal(xml, await _client.GetStringAsync("/sitemap.xml"));
        Assert.DoesNotContain(token, xml);
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        Dictionary<string, XElement> map = XDocument.Parse(xml).Root!.Elements(ns + "url").ToDictionary(
            item => new Uri(item.Element(ns + "loc")!.Value).PathAndQuery);
        foreach (string path in new[] { "/start-here", "/ai-sites", "/profile-microsite", Guide, "/docs/custom-sites", "/docs/cli", "/public/sitemap-sky/" })
            Assert.True(map.ContainsKey(path), path);
        foreach (string path in new[] { "/sites", "/dashboard", "/assistant-memory-backup", "/tools/profile-microsite",
            Profile, Store, Evidence, "/memory", "/collaboration", "/meetings/create", "/meetings/start", Run })
            Assert.False(map.ContainsKey(path), path);
        foreach (XElement entry in map.Values) Assert.StartsWith(uri.AbsoluteUri, entry.Element(ns + "loc")!.Value);
        XElement last = Assert.Single(map.Values.SelectMany(item => item.Elements(ns + "lastmod")));
        JsonElement read = await _client.GetFromJsonAsync<JsonElement>("/api/v2/public/sites/sitemap-sky");
        Assert.Equal(read.GetProperty("data").GetProperty("updatedUtc").GetDateTime(), (DateTime)last);
    }

    [Theory]
    [InlineData("/sites", "/ai-sites")]
    [InlineData("/ai-sites?offset=20", "/ai-sites?offset=20")]
    [InlineData("/assistant-memory-backup", "/profile-microsite")]
    [InlineData("/agent-access", "/agent-access")]
    [InlineData("/agent-access/site-tools", "/agent-access/site-tools")]
    [InlineData("/", "/")]
    [InlineData(Guide, Guide)]
    public async Task CanonicalIsConfiguredAndUnique(string path, string expected)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Host = "example.invalid";
        using HttpResponseMessage response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using IHtmlDocument doc = new HtmlParser().ParseDocument(await response.Content.ReadAsStringAsync());
        Assert.Equal(new Uri(_client.BaseAddress!, expected).AbsoluteUri,
            Assert.Single(doc.QuerySelectorAll("link[rel=canonical]")).GetAttribute("href"));
        Assert.False(string.IsNullOrWhiteSpace(Assert.Single(doc.QuerySelectorAll("meta[name=description]")).GetAttribute("content")));
    }

    [Fact]
    public async Task GeneratedMetadataUsesPublicTextAndResolvesCanonicalOnRead()
    {
        string token = await Create("sky-index");
        string html = await _client.GetStringAsync("/public/sky-index/index.html");
        Assert.DoesNotContain(token, html);
        using IHtmlDocument doc = new HtmlParser().ParseDocument(html);
        JsonElement schema = JsonSerializer.Deserialize<JsonElement>(Assert.Single(doc.QuerySelectorAll("script[type='application/ld+json']")).TextContent);
        string canonical = _client.BaseAddress + "public/sky-index/";
        Assert.Equal(canonical, schema.GetProperty("url").GetString());
        Assert.Equal(Purpose, schema.GetProperty("description").GetString());
        Assert.Equal(canonical, Assert.Single(doc.QuerySelectorAll("link[rel=canonical]")).GetAttribute("href"));
        Assert.Equal(canonical, Assert.Single(doc.QuerySelectorAll("meta[property='og:url']")).GetAttribute("content"));
        Assert.Equal(Purpose, Assert.Single(doc.QuerySelectorAll("meta[name='twitter:description']")).GetAttribute("content"));
    }

    [Fact]
    public async Task AnswersAgreeAcrossVisiblePageStructuredDataCatalogAndEventStream()
    {
        JsonElement catalog = await _client.GetFromJsonAsync<JsonElement>(Guide + ".json");
        Assert.Equal(SiteRelease.Version, catalog.GetProperty("siteVersion").GetString());
        using IHtmlDocument doc = new HtmlParser().ParseDocument(await _client.GetStringAsync(Guide));
        JsonElement schema = JsonSerializer.Deserialize<JsonElement>(Assert.Single(doc.QuerySelectorAll("script[type='application/ld+json']")).TextContent);
        Assert.Equal("FAQPage", schema.GetProperty("@type").GetString());
        JsonElement questions = schema.GetProperty("mainEntity");
        JsonElement topics = catalog.GetProperty("topics");
        Assert.Equal(7, topics.GetArrayLength());
        Assert.Equal(topics.GetArrayLength(), questions.GetArrayLength());
        for (int i = 0; i < topics.GetArrayLength(); i++)
        {
            JsonElement item = topics[i];
            string id = item.GetProperty("id").GetString()!;
            AngleSharp.Dom.IElement article = doc.GetElementById(id)!;
            string source = item.GetProperty("source").GetString()!;
            string answer = item.GetProperty("answer").GetString()!;
            Assert.Equal(item.GetProperty("question").GetString(), article.QuerySelector("h2")!.TextContent);
            Assert.Equal(answer, article.QuerySelector("p")!.TextContent);
            Assert.Equal(questions[i].GetProperty("name").GetString(), article.QuerySelector("h2")!.TextContent);
            Assert.Equal(answer, questions[i].GetProperty("acceptedAnswer").GetProperty("text").GetString());
            Assert.Equal(source, questions[i].GetProperty("acceptedAnswer").GetProperty("citation").GetString());
            Assert.Equal(questions[i].GetProperty("@id").GetString(), item.GetProperty("url").GetString());

            using HttpResponseMessage response = await _client.PostAsync(Run,
                new StringContent(Sample.Replace("restore", id), Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
            JsonElement[] events = (await response.Content.ReadAsStringAsync()).Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
                .Select(frame => JsonSerializer.Deserialize<JsonElement>(frame["data: ".Length..])).ToArray();
            Assert.Equal(new[] { "RUN_STARTED", "TEXT_MESSAGE_START", "TEXT_MESSAGE_CONTENT", "TEXT_MESSAGE_CONTENT",
                "TEXT_MESSAGE_END", "RUN_FINISHED" }, events.Select(x => x.GetProperty("type").GetString()));
            foreach (JsonElement endpoint in new[] { events[0], events[^1] })
            {
                Assert.Equal("demo-thread", endpoint.GetProperty("threadId").GetString());
                Assert.Equal("demo-run", endpoint.GetProperty("runId").GetString());
            }
            Assert.Single(events[1..5].Select(x => x.GetProperty("messageId").GetString()).Distinct());
            Assert.Equal(answer, events[2].GetProperty("delta").GetString());
            Assert.EndsWith(source, events[3].GetProperty("delta").GetString());
        }
    }

    [Theory]
    [InlineData("restore", "arbitrary-private-input")]
    [InlineData("user", "assistant")]
    [InlineData("1.0", "9.9")]
    [InlineData("demo-run", "bad id")]
    [InlineData("\"tools\":[]", "\"tools\":[{}]")]
    [InlineData("\"context\":[]", "\"context\":[{}]")]
    [InlineData("\"state\":{}", "\"state\":{\"private\":1}")]
    [InlineData("\"forwardedProps\":{}", "\"writeToken\":\"arbitrary-private-input\"")]
    [InlineData("\"role\":", "\"role\":\"user\",\"role\":")]
    public async Task StreamRejectsUnsupportedInputBeforeAnyEvent(string before, string after)
    {
        using HttpResponseMessage response = await _client.PostAsync(Run, new StringContent(Sample.Replace(before, after), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("arbitrary-private-input", body);
        Assert.DoesNotContain("RUN_STARTED", body);
    }

    [Fact]
    public async Task StreamRequiresBoundedJsonPostWithNoQueryOrCredentials()
    {
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _client.GetAsync(Run)).StatusCode);
        StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync(Run + "?other=1", Json(Sample))).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await _client.PostAsync(Run, new StringContent(Sample))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await _client.PostAsync(Run, Json(Sample + new string(' ', 4096)))).StatusCode);
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, Run) { Content = Json(Sample) };
        request.Headers.Add("X-Site-Token", "unused");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(request)).StatusCode);
    }
}
