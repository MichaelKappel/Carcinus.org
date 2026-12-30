using System.Net;
using System.Text.Json;
using Xunit;

namespace Carcinus.IntegrationTests;

public class LiveSiteContentTests
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = new Uri("https://carcinus.org")
    };

    [LiveReadTheory]
    [InlineData("/", "Carcinus.org")]
    [InlineData("/docs/custom-sites", "HTML")]
    [InlineData("/sites", "AI Sites")]
    [InlineData("/why-seo", "SEO")]
    [InlineData("/changelog", "Changelog")]
    [InlineData("/starter-template", "Template")]
    public async Task Page_Should_ReturnOk_AndContainExpectedContent(string path, string expectedSnippet)
    {
        using HttpResponseMessage response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains(expectedSnippet, html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Stack trace", html, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadTheory]
    [InlineData("/")]
    [InlineData("/ai-sites")]
    [InlineData("/docs/custom-sites")]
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
        using HttpResponseMessage response = await Client.GetAsync(path);
        Assert.True((int)response.StatusCode < 400, $"Expected non-error status for '{path}', got {(int)response.StatusCode} ({response.StatusCode}).");

        string body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("An error occurred while processing your request", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Development Mode", body, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadFact]
    public async Task PublishedDirectory_ReturnsBoundedPublicMetadata()
    {
        using HttpResponseMessage response = await Client.GetAsync("/api/v2/public/sites?limit=3");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement items = doc.RootElement.GetProperty("data").GetProperty("items");
        Assert.True(items.GetArrayLength() <= 3);
        foreach (JsonElement item in items.EnumerateArray())
        {
            string[] keys = item.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.Equal(new[] { "description", "publicUrl", "slug", "title", "updatedUtc" }, keys);
        }
    }

    [LiveReadFact]
    public async Task CommonNotFoundRoute_Should_Return404()
    {
        using HttpResponseMessage response = await Client.GetAsync("/this-route-should-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [LiveReadTheory]
    [Trait("Category", "LiveApi")]
    [InlineData("/api/v2/sites/starter-template", "htmlTemplate")]
    [InlineData("/api/v2/public/sites?limit=3", "items")]
    public async Task ApiRoutes_Should_ReturnOk_AndExpectedContent(string path, string expectedSnippet)
    {
        using HttpResponseMessage response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains(expectedSnippet, body, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadFact]
    [Trait("Category", "LiveApi")]
    public async Task PublishedSites_Should_BeSortedBySlug()
    {
        using HttpResponseMessage response = await Client.GetAsync("/api/v2/public/sites?limit=50");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument doc = JsonDocument.Parse(body);
        JsonElement arr = doc.RootElement.GetProperty("data").GetProperty("items");
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);

        string? prev = null;
        foreach (JsonElement item in arr.EnumerateArray())
        {
            string current = item.GetProperty("slug").GetString()!;

            if (prev is not null)
            {
                Assert.True(string.CompareOrdinal(prev, current) <= 0);
            }
            prev = current;
        }
    }
}
