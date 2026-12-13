using Carcinus.Application.PublicRead;
using System.Text.Encodings.Web;
using System.Diagnostics;
using System.Xml.Linq;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace Carcinus.Web.Controllers;

public class HomeController : Controller
{
    private readonly IWebHostEnvironment _env;
    private readonly IMemoryCache _cache;
    private readonly PublicReadService _publicRead;
    private readonly ILogger<HomeController> _logger;
    private readonly IConfiguration _configuration;

    private const string PublicPathCacheKey = "sitemap.public-paths";

    public HomeController(
        IWebHostEnvironment env,
        IMemoryCache cache,
        PublicReadService publicRead,
        ILogger<HomeController> logger,
        IConfiguration configuration)
    {
        _env = env;
        _cache = cache;
        _publicRead = publicRead;
        _logger = logger;
        _configuration = configuration;
    }

    public IActionResult Index() => View();
    [HttpGet]
    public async Task<IActionResult> PublicDirectory(int offset = 0, CancellationToken ct = default)
    {
        var result = await _publicRead.ListSitesAsync(offset, PublicReadCatalog.MaxPageSize, ct);
        Response.Headers.CacheControl = "no-store";
        if (result.Code == "unavailable") Response.StatusCode = 503;
        if (result.Code == "invalid_input" || !ModelState.IsValid) return BadRequest();
        return View(result);
    }
    public IActionResult PublicInstructions() => View();
    public IActionResult PublicWhy() => View();
    public IActionResult Changelog() => View();
    public IActionResult StarterTemplate() => View();
    public IActionResult AssistantMemoryBackup() => View();
    public IActionResult GovernedAiMemoryBackup() => View();
    public IActionResult AboutMike() => View();
    public IActionResult Status() => View();
    public IActionResult Dashboard() => View();
    public IActionResult StartHere() => View();

    [HttpGet("/start-here")]
    public IActionResult StartHereAlias() => View("StartHere");

    public IActionResult RedirectTemplates() => RedirectToAction("Index", "Templates");

    public IActionResult Meetings() => View();
    public IActionResult MeetingsCreate() => View("Collaboration");
    public IActionResult MeetingRoom(string meetingCode) { ViewBag.MeetingCode = meetingCode; return View("Collaboration"); }
    public IActionResult AgentMemory() => View("Memory");
    public IActionResult SiteManager() => View();
    public IActionResult DocsApiV2() => View();
    [HttpGet("/meetings/start")]
    public IActionResult StartMeeting() => View("Collaboration");
    [HttpGet("/meetings/open")]
    public async Task<IActionResult> ListOpenMeetings([FromServices] Carcinus.Infrastructure.Collaboration.MeetingService meetings, CancellationToken ct) => Json(await meetings.List("Open", 0, 20, ct));

    public IActionResult Docs() => View();
    public IActionResult DocsApi() => View();
    public IActionResult DocsAgents() => View();
    public IActionResult DocsCli() => View();

    public IActionResult TeleodynamicAiCarcinus() => View();
    public IActionResult TeleodynamicConceptMap() => View();
    public IActionResult TeleodynamicClaimStatus() => View();
    public IActionResult TeleodynamicAgentBoundaryModel() => View();
    public IActionResult TeleodynamicEvaluationHandoff() => View();
    public IActionResult TeleodynamicEvaluationTemplateBuilder() => View();
    public IActionResult TeleodynamicFaq() => View();
    public IActionResult TeleodynamicPacketGallery() => View();
    public IActionResult TeleodynamicPacketGalleryDetail(string slug) { ViewBag.Slug = slug; return View(); }
    public IActionResult TeleodynamicGlossary() => View();
    public IActionResult TeleodynamicDemoAgent() => View();
    public IActionResult TeleodynamicComparisonMatrix() => View();
    public IActionResult TeleodynamicResearchIndex() => View();
    public IActionResult TeleodynamicPacketSchema() => View();
    public IActionResult TeleodynamicRoadmap() => View();
    public IActionResult TeleodynamicOnboarding() => View();
    public IActionResult TeleodynamicDashboardMetrics() => View();
    public IActionResult TeleodynamicReviewerToolkit() => View();
    public IActionResult TeleodynamicI18n() => View();
    public IActionResult TeleodynamicEvidenceArchive() => View();
    public IActionResult TeleodynamicAgentDirectory() => View();
    public IActionResult TeleodynamicAgentDirectoryDetail(string slug) { ViewBag.Slug = slug; return View(); }
    public IActionResult TeleodynamicMethodology() => View();
    public IActionResult TeleodynamicWalkthrough() => View();
    public IActionResult TeleodynamicSearch() => View();
    public IActionResult TeleodynamicSiteMapReference() => View();
    public IActionResult TeleodynamicApiExamples() => View();
    public IActionResult TeleodynamicContribute() => View();
    public IActionResult TeleodynamicContentHealth() => View();
    public IActionResult TeleodynamicVersionTimeline() => View();
    public IActionResult TeleodynamicPdfReport() => View();
    public IActionResult TeleodynamicTestimonials() => View();
    public IActionResult TeleodynamicPerformance() => View();
    public IActionResult TeleodynamicStructuredData() => View();
    public IActionResult TeleodynamicI18nTokens() => View();
    public IActionResult TeleodynamicReportComparison() => View();
    public IActionResult TeleodynamicSimulation() => View();
    public IActionResult TeleodynamicAccessibility() => View();

    public async Task<IActionResult> SiteMap()
    {
        var paths = await GetPublicSitePathsAsync();
        return View(paths);
    }

    public async Task<IActionResult> SitemapXml()
    {
        var baseUrl = PublicReadService.ParseOrigin(_configuration["Web:BaseUrl"]).Value.GetLeftPart(UriPartial.Authority);
        var staticPaths = new[]
        {
            "/", "/ai-sites", "/instructions", "/starter-template", "/profile-microsite", "/profile-microsite/create", "/tools/profile-microsite", "/assistant-memory-backup", "/tools/assistant-memory-backup", "/governed-ai-memory-backup",
            "/why-seo", "/about-mike", "/changelog", "/terms", "/status", "/site-map",
            "/meetings", "/meetings/create", "/meetings/start", "/collaboration", "/start-here", "/docs", "/docs/api-v2", "/templates/", "/dashboard", "/memory", "/sites",
            "/teleodynamic-ai-carcinus", "/teleodynamic-ai-carcinus/concept-map",
            "/teleodynamic-ai-carcinus/claim-status", "/teleodynamic-ai-carcinus/agent-boundary-model",
            "/teleodynamic-ai-carcinus/evaluation-handoff", "/teleodynamic-ai-carcinus/evaluation-template-builder",
            "/teleodynamic-ai-carcinus/faq", "/teleodynamic-ai-carcinus/glossary",
            "/teleodynamic-ai-carcinus/evaluation-packet-gallery",
            "/teleodynamic-ai-carcinus/demo-agent", "/teleodynamic-ai-carcinus/comparison-matrix",
            "/teleodynamic-ai-carcinus/research-index", "/teleodynamic-ai-carcinus/evaluation-packet-schema",
            "/teleodynamic-ai-carcinus/roadmap", "/teleodynamic-ai-carcinus/onboarding",
            "/teleodynamic-ai-carcinus/dashboard-metrics", "/teleodynamic-ai-carcinus/reviewer-toolkit",
            "/teleodynamic-ai-carcinus/i18n", "/teleodynamic-ai-carcinus/evidence-archive",
            "/teleodynamic-ai-carcinus/agent-directory", "/teleodynamic-ai-carcinus/methodology",
            "/teleodynamic-ai-carcinus/walkthrough", "/teleodynamic-ai-carcinus/search",
            "/teleodynamic-ai-carcinus/site-map-reference", "/teleodynamic-ai-carcinus/api-examples",
            "/teleodynamic-ai-carcinus/contribute", "/teleodynamic-ai-carcinus/content-health",
            "/teleodynamic-ai-carcinus/version-timeline", "/teleodynamic-ai-carcinus/pdf-report",
            "/teleodynamic-ai-carcinus/testimonials", "/teleodynamic-ai-carcinus/performance",
            "/teleodynamic-ai-carcinus/structured-data", "/teleodynamic-ai-carcinus/report-comparison",
            "/teleodynamic-ai-carcinus/simulation", "/teleodynamic-ai-carcinus/accessibility",
            "/.well-known/uaix-capacity.json"
        };

        var publishedPaths = await GetPublicSitePathsAsync();
        var allPaths = staticPaths.Concat(publishedPaths).Distinct(StringComparer.OrdinalIgnoreCase);

        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urlset = new XElement(ns + "urlset",
            new XAttribute(XNamespace.Xmlns + "xhtml", "http://www.w3.org/1999/xhtml"),
            allPaths.Select((path, i) => new XElement(ns + "url",
                new XElement(ns + "loc", $"{baseUrl}{path}"),
                new XElement(ns + "lastmod", DateTime.UtcNow.ToString("O")),
                new XElement(ns + "changefreq", path == "/" ? "daily" : "weekly"),
                new XElement(ns + "priority", path == "/" ? "1.0" : "0.8"))));

        return Content(new XDocument(urlset).ToString(), "application/xml; charset=utf-8");
    }

    [HttpGet("public/{botName}")]
    [HttpHead("public/{botName}")]
    [HttpGet("public/{botName}/index.html")]
    [HttpHead("public/{botName}/index.html")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PublicSite(string botName, CancellationToken ct)
    {
        var result = await _publicRead.GetContentAsync(botName, ct);
        if (result.Code == "unavailable") return StatusCode(503);
        if (result.Data is not { } content) return NotFound();
        var site = content.Metadata;
        string html = content.Html.Replace("{{Content}}", HtmlEncoder.Default.Encode(content.Markdown ?? ""));
        string title = HtmlEncoder.Default.Encode(site.Title);
        string description = HtmlEncoder.Default.Encode(site.Description ?? site.Title);
        string url = HtmlEncoder.Default.Encode(site.PublicUrl);
        // Only trusted placeholders are expanded; authored HTML remains the public artifact.
        html = html.Replace("{{title}}", title).Replace("{{description}}", description)
            .Replace("{{canonicalUrl}}", url).Replace("{{publicUrl}}", url)
            .Replace("{{lastUpdatedUtc}}", site.UpdatedUtc.ToString("O"));
        foreach (string field in new[] { "githubUrl", "xUrl", "discordUrl", "capability1", "capability2", "capability3", "runtimeVersion", "monitoringUrl", "docsIndex", "sources", "sla", "escalationPath", "handoffPolicy", "memoryPolicy", "evidencePolicy", "methodology", "findings", "dataSources" })
            html = html.Replace("{{" + field + "}}", "");
        html = html.Replace("{{status}}", "Published").Replace("{{currentStatus}}", "Active");
        // Do not allow arbitrary published scripts to act with the site's own origin authority.
        HttpContext.Items["Carcinus.PublicHtml"] = true;
        if (!html.Contains("og:title", StringComparison.OrdinalIgnoreCase))
        {
            int headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
            if (headEnd >= 0) html = html.Insert(headEnd, $"<meta property=\"og:title\" content=\"{title}\"><meta property=\"og:description\" content=\"{description}\"><link rel=\"canonical\" href=\"{url}\">");
        }
        return Content(html, "text/html; charset=utf-8");
    }

    [HttpPost("internal/sitemap-cache/invalidate")]
    public IActionResult InvalidateSitemapCache()
    {
        var expected = _configuration["Sitemap:InvalidateKey"];
        var provided = Request.Headers["X-Sitemap-Invalidate-Key"].ToString();

        if (!string.IsNullOrWhiteSpace(expected))
        {
            if (!string.Equals(expected, provided, StringComparison.Ordinal))
                return Unauthorized();
        }
        else
        {
            var remoteIp = HttpContext.Connection.RemoteIpAddress;
            if (remoteIp is null || !System.Net.IPAddress.IsLoopback(remoteIp))
                return Unauthorized();
        }

        _cache.Remove(PublicPathCacheKey);
        return Ok(new { invalidated = true });
    }

    public IActionResult Terms() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel
    {
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
    });

    private async Task<List<string>> GetPublicSitePathsAsync()
    {
        var paths = new List<string>();
        int? offset = 0;
        while (offset is int current)
        {
            var result = await _publicRead.ListSitesAsync(current, PublicReadCatalog.MaxPageSize, HttpContext.RequestAborted);
            if (result.Data is not { } page) return [];
            paths.AddRange(page.Items.Select(site => new Uri(site.PublicUrl).AbsolutePath));
            offset = page.NextOffset;
        }
        return paths;
    }
}
