using System.Net;
using System.Text.Json;
using Xunit;

namespace Carcinus.IntegrationTests;

public sealed class RouteRecoveryTests
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri("https://carcinus.org") };

    [LiveReadTheory]
    [InlineData("/", "Carcinus")]
    [InlineData("/sites", "AI Sites")]
    [InlineData("/dashboard", "Dashboard")]
    [InlineData("/start-here", "Get Started")]
    [InlineData("/about-mike", "Mike")]
    [InlineData("/changelog", "Changelog")]
    [InlineData("/docs", "Documentation")]
    [InlineData("/docs/api", "API")]
    [InlineData("/docs/custom-sites", "HTML")]
    [InlineData("/docs/cli", "CLI")]
    [InlineData("/starter-template", "Template")]
    [InlineData("/why-seo", "SEO")]
    [InlineData("/terms", "Beta")]
    [InlineData("/status", "Status")]
    [InlineData("/site-map", "Site Map")]
    public async Task PublicPage_Returns200(string path, string snippet)
    {
        using HttpResponseMessage r = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains(snippet, body, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadTheory]
    [InlineData("/robots.txt")]
    [InlineData("/llms.txt")]
    [InlineData("/sitemap.xml")]
    [InlineData("/api/v2/public/capabilities")]
    [InlineData("/api/v2/public/sites")]
    [InlineData("/.well-known/ai-agent.json")]
    [InlineData("/.well-known/openapi.json")]
    [InlineData("/templates/index.json")]
    [InlineData("/agent/report/health")]
    public async Task ApiRoute_Returns200(string path)
    {
        using HttpResponseMessage r = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [LiveReadTheory]
    [InlineData("/api/v2/public/capabilities")]
    [InlineData("/api/v2/public/sites")]
    [InlineData("/llms.txt")]
    [InlineData("/.well-known/ai-agent.json")]
    public async Task PublicEndpoint_NoSecrets(string path)
    {
        using HttpResponseMessage r = await Client.GetAsync(path);
        string body = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain("writeTokenHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("writeTokenSalt", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connectionString", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("privateKey", body, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadFact]
    public async Task SitemapXml_IsValid()
    {
        using HttpResponseMessage r = await Client.GetAsync("/sitemap.xml");
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains("<urlset", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<loc>", body, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadFact]
    public async Task AiAgentJson_IsValidJson()
    {
        using HttpResponseMessage r = await Client.GetAsync("/.well-known/ai-agent.json");
        Assert.Equal("application/json", r.Content.Headers.ContentType?.MediaType);
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains("capabilities", body, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadFact]
    public async Task OpenApiJson_IsValidOpenApi()
    {
        using HttpResponseMessage r = await Client.GetAsync("/.well-known/openapi.json");
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains("\"openapi\"", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"paths\"", body, StringComparison.OrdinalIgnoreCase);
    }

    [LiveReadFact]
    public async Task PublishedDirectory_DoesNotDisclosePrivateFields()
    {
        using HttpResponseMessage r = await Client.GetAsync("/api/v2/public/sites?limit=1");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using JsonDocument doc = System.Text.Json.JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        foreach (JsonElement item in doc.RootElement.GetProperty("data").GetProperty("items").EnumerateArray())
        {
            Assert.False(item.TryGetProperty("htmlTemplate", out _));
            Assert.False(item.TryGetProperty("contactEmail", out _));
            Assert.False(item.TryGetProperty("writeToken", out _));
        }
    }
}
