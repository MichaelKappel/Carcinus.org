using System.Net;
using Xunit;

namespace Carcinus.IntegrationTests;

public sealed class RouteRecoveryTests
{
    private static readonly HttpClient Client = new() { BaseAddress = new Uri("https://carcinus.org") };

    [Theory]
    [InlineData("/", "Carcinus")]
    [InlineData("/sites", "AI Sites")]
    [InlineData("/dashboard", "Dashboard")]
    [InlineData("/start-here", "Get Started")]
    [InlineData("/about-mike", "Mike")]
    [InlineData("/changelog", "Changelog")]
    [InlineData("/instructions", "API")]
    [InlineData("/docs", "Documentation")]
    [InlineData("/docs/api", "API")]
    [InlineData("/docs/agents", "Agent")]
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

    [Theory]
    [InlineData("/robots.txt")]
    [InlineData("/llms.txt")]
    [InlineData("/sitemap.xml")]
    [InlineData("/api/health")]
    [InlineData("/api/v2/sites/published")]
    [InlineData("/.well-known/ai-agent.json")]
    [InlineData("/.well-known/openapi.json")]
    [InlineData("/templates/index.json")]
    [InlineData("/agent/report/health")]
    [InlineData("/diagnostics/bots")]
    [InlineData("/public/carcinus/")]
    [InlineData("/public/carcinus/agent.json")]
    [InlineData("/public/carcinus/llms.txt")]
    public async Task ApiRoute_Returns200(string path)
    {
        using HttpResponseMessage r = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/v2/sites/published")]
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

    [Fact]
    public async Task SitemapXml_IsValid()
    {
        using HttpResponseMessage r = await Client.GetAsync("/sitemap.xml");
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains("<urlset", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<loc>", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AiAgentJson_IsValidJson()
    {
        using HttpResponseMessage r = await Client.GetAsync("/.well-known/ai-agent.json");
        Assert.Equal("application/json", r.Content.Headers.ContentType?.MediaType);
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains("capabilities", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OpenApiJson_IsValidOpenApi()
    {
        using HttpResponseMessage r = await Client.GetAsync("/.well-known/openapi.json");
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains("\"openapi\"", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"paths\"", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PublicBot_HasNoRawPlaceholders()
    {
        using HttpResponseMessage r = await Client.GetAsync("/public/testbb111709/");
        string body = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain("{{title}}", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{{description}}", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PublicBot_HasSeoTags()
    {
        using HttpResponseMessage r = await Client.GetAsync("/public/carcinus/");
        string body = await r.Content.ReadAsStringAsync();
        Assert.Contains("<title>", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("description", body, StringComparison.OrdinalIgnoreCase);
    }
}
