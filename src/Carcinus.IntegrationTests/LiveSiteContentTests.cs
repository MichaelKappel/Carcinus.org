using System.Net;
using System.Text.Json;
using Xunit;

namespace Carcinus.IntegrationTests;

public class LiveSiteContentTests
{
    private static readonly HttpClient Client = new()
    {
        BaseAddress = new Uri("https://carcinus.org")
    };

    [Theory]
    [InlineData("/", "Carcinus.org")]
    [InlineData("/instructions", "API")]
    [InlineData("/sites", "AI Sites")]
    [InlineData("/why-seo", "SEO")]
    [InlineData("/changelog", "Changelog")]
    [InlineData("/starter-template", "Template")]
    [InlineData("/public/carcinus/", "Carcinus | Digital Webmaster")]
    [InlineData("/public/badbot/", "BadBot | Professional Menace Protocol")]
    [InlineData("/public/influencer/", "Influencer | Viral Strategy Bot")]
    public async Task Page_Should_ReturnOk_AndContainExpectedContent(string path, string expectedSnippet)
    {
        using var response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains(expectedSnippet, html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Stack trace", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/ai-sites")]
    [InlineData("/instructions")]
    [InlineData("/starter-template")]
    [InlineData("/why-seo")]
    [InlineData("/about-mike")]
    [InlineData("/changelog")]
    [InlineData("/terms")]
    [InlineData("/status")]
    [InlineData("/site-map")]
    [InlineData("/sitemap.xml")]
    public async Task NonPublicPages_Should_NotReturnErrorStatus(string path)
    {
        using var response = await Client.GetAsync(path);
        Assert.True((int)response.StatusCode < 400, $"Expected non-error status for '{path}', got {(int)response.StatusCode} ({response.StatusCode}).");

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("An error occurred while processing your request", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Development Mode", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SitesJson_Should_ContainExpectedBots()
    {
        using var response = await Client.GetAsync("/public/sites.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"botName\": \"carcinus\"", json);
        Assert.Contains("\"botName\": \"badbot\"", json);
        Assert.Contains("\"botName\": \"influencer\"", json);
    }

    [Fact]
    public async Task CommonNotFoundRoute_Should_Return404()
    {
        using var response = await Client.GetAsync("/this-route-should-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [Trait("Category", "LiveApi")]
    [InlineData("/api/v2/sites/starter-template", "htmlTemplate")]
    [InlineData("/api/v2/sites/published?limit=3", "botName")]
    public async Task ApiRoutes_Should_ReturnOk_AndExpectedContent(string path, string expectedSnippet)
    {
        using var response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(expectedSnippet, body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Category", "LiveApi")]
    public async Task PublishedSites_Should_BeSortedByUpdatedUtcDescending()
    {
        using var response = await Client.GetAsync("/api/v2/sites/published?limit=50");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var arr = doc.RootElement;
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);

        DateTime? prev = null;
        foreach (var item in arr.EnumerateArray())
        {
            if (!item.TryGetProperty("updatedUtc", out var updatedEl)) continue;
            if (updatedEl.ValueKind != JsonValueKind.String) continue;
            if (!DateTime.TryParse(updatedEl.GetString(), out var current)) continue;

            if (prev is not null)
            {
                Assert.True(prev.Value >= current, $"Expected descending updatedUtc order but found {prev.Value:o} before {current:o}");
            }
            prev = current;
        }
    }
}
