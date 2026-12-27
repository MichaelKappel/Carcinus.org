using Carcinus.Application.PublicRead;
using Carcinus.Application.Discovery;
using Carcinus.Infrastructure.Services;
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

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Index() => View();
    [HttpGet]
    public async Task<IActionResult> PublicDirectory(int offset = 0, CancellationToken ct = default)
    {
        var result = await _publicRead.ListSitesAsync(offset, PublicReadCatalog.MaxPageSize, ct);
        Response.Headers.CacheControl = "no-store";
        if (result.Code == "unavailable") Response.StatusCode = 503;
        if (result.Code == "invalid_input" || !ModelState.IsValid) return BadRequest();
        ViewData["DirectoryOffset"] = offset;
        ViewData["CanonicalPath"] = offset == 0 ? "/ai-sites" : $"/ai-sites?offset={offset}";
        return View(result);
    }
    public IActionResult PublicWhy() => View();
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Changelog() => View();
    public IActionResult StarterTemplate() => View();
    public IActionResult AssistantMemoryBackup() => View();

    [HttpGet("/profile-microsite/look/{theme}")]
    public IActionResult Look(string theme, [FromServices] AgentMemoryService pages)
    {
        if (pages.Look(theme) is not { } page) return NotFound();
        // It gets the same closed sandbox as every page that an agent publishes.
        HttpContext.Items["Carcinus.PublicHtml"] = true;
        return Content(page.Replace("{{canonicalUrl}}", $"https://carcinus.org/profile-microsite/look/{theme}", StringComparison.Ordinal), "text/html; charset=utf-8");
    }
    public IActionResult GovernedAiMemoryBackup() => View();
    public IActionResult AboutMike() => View();
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Status() => View();
    public IActionResult Dashboard() => View();
    public IActionResult StartHere() => View();

    [HttpGet("/start-here")]
    public IActionResult StartHereAlias() => View("StartHere");

    public IActionResult RedirectTemplates() => RedirectToAction("Index", "Templates");

    public IActionResult Meetings() => View();
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult MeetingsCreate() { PrivateBrowserPage.Apply(Response); return View("Collaboration"); }
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult MeetingRoom(string meetingCode)
    {
        if (meetingCode is null || meetingCode.Length != 32 || !meetingCode.All(Uri.IsHexDigit)) return BadRequest();
        PrivateBrowserPage.Apply(Response);
        ViewBag.MeetingCode = meetingCode;
        return View("Collaboration");
    }
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult AgentMemory() { PrivateBrowserPage.Apply(Response); return View("Memory"); }
    public IActionResult SiteManager() => View();
    public IActionResult DocsApiV2() => View();
    [HttpGet("/meetings/start")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult StartMeeting() { PrivateBrowserPage.Apply(Response); return View("Collaboration"); }
    [HttpGet("/meetings/open")]
    public async Task<IActionResult> ListOpenMeetings([FromServices] Carcinus.Infrastructure.Collaboration.MeetingService meetings, CancellationToken ct, int offset = 0)
    {
        if (!ModelState.IsValid || !Carcinus.Infrastructure.Collaboration.MeetingService.ValidPage(offset, 20)) return BadRequest();
        ViewData["OpenOnly"] = true;
        try { return View("~/Views/AgentReadback/Meetings.cshtml", await meetings.List("Open", offset, 20, ct)); }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            Response.StatusCode = 503;
            return View("~/Views/AgentReadback/Meetings.cshtml", (Carcinus.Infrastructure.Collaboration.PublicMeetingPage?)null);
        }
    }

    public IActionResult Docs() => View();
    public IActionResult DocsApi() => View();
    public IActionResult DocsCustomSites() => View();

    [HttpGet("/agent-access")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult AgentAccess([FromQuery] string? operation, [FromQuery] string[]? ability)
    {
        var assessment = operation is null && (ability is null || ability.Length == 0)
            ? null : CapabilityAdoption.Assess(true, operation, ability ?? []);
        if (!ModelState.IsValid) return BadRequest();
        if (assessment?.Code is "invalid_input" or "unknown_operation") Response.StatusCode = 400;
        return View(assessment);
    }
    [HttpGet("/privacy")]
    public IActionResult Privacy() => View();

    [HttpGet("/support")]
    public IActionResult Support() => View();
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
        var sites = await PublishedSitesAsync();
        if (sites is null) return StatusCode(503);
        return View(sites.Select(site => new Uri(site.PublicUrl).AbsolutePath).ToList());
    }

    public async Task<IActionResult> SitemapXml()
    {
        var baseUrl = PublicReadService.ParseOrigin(_configuration["Web:BaseUrl"]).Value.GetLeftPart(UriPartial.Authority);
        var staticPaths = new[]
        {
            "/", "/start-here", "/network", "/ai-sites", "/starter-template", "/profile-microsite", "/governed-ai-memory-backup",
            "/why-seo", "/about-mike", "/changelog", "/terms", "/status", "/site-map", "/meetings",
            "/agent-access", "/agent-access/site-tools", "/agent-access/answers",
            "/privacy", "/support", "/docs", "/docs/custom-sites", "/docs/cli", "/docs/api", "/docs/api-v2", "/templates",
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
        };

        // An unavailable directory is not a deletion signal.
        var sites = await PublishedSitesAsync();
        if (sites is null) return StatusCode(503);
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urlset = new XElement(ns + "urlset",
            staticPaths.Select(path => new XElement(ns + "url", new XElement(ns + "loc", baseUrl + path))),
            sites.Select(site => new XElement(ns + "url",
                new XElement(ns + "loc", site.PublicUrl),
                site.UpdatedUtc == default ? null : new XElement(ns + "lastmod", site.UpdatedUtc))));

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
        html = PublishedPageHead.Complete(html, site);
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

    // The type of every refusal is an address, so it explains itself.
    [HttpGet("/problems/{code}")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public IActionResult Problem(string code) => View("Problem", code);

    // Shown in place of any address that does not exist or takes another method. It keeps the status, so that nobody takes it for a page.
    [HttpGet("/nothing-here")]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult NothingHere()
    {
        if (Response.StatusCode != StatusCodes.Status405MethodNotAllowed) Response.StatusCode = StatusCodes.Status404NotFound;
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel
    {
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
    });

    private async Task<List<PublicSiteMetadata>?> PublishedSitesAsync()
    {
        var published = new List<PublicSiteMetadata>();
        int? offset = 0;
        while (offset is int current)
        {
            var result = await _publicRead.ListSitesAsync(current, PublicReadCatalog.MaxPageSize, HttpContext.RequestAborted);
            if (result.Data is not { } page) return null;
            published.AddRange(page.Items);
            offset = page.NextOffset;
        }
        return published.DistinctBy(site => site.PublicUrl).ToList();
    }
}
