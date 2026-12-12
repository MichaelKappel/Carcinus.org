using System.Diagnostics;
using System.Xml.Linq;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Web.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace Carcinus.Web.Controllers;

public class HomeController : Controller
{
    private readonly IWebHostEnvironment _env;
    private readonly IMemoryCache _cache;
    private readonly IMediator _mediator;
    private readonly ILogger<HomeController> _logger;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpFactory;

    private const string PublicPathCacheKey = "sitemap.public-paths";

    public HomeController(
        IWebHostEnvironment env,
        IMemoryCache cache,
        IMediator mediator,
        ILogger<HomeController> logger,
        IConfiguration configuration,
        IHttpClientFactory httpFactory)
    {
        _env = env;
        _cache = cache;
        _mediator = mediator;
        _logger = logger;
        _configuration = configuration;
        _httpFactory = httpFactory;
    }

    public IActionResult Index() => View();
    public IActionResult PublicDirectory() => View();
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
    public IActionResult MeetingsCreate() => View();
    public async Task<IActionResult> MeetingRoom(string meetingCode)
    {
        ViewBag.MeetingCode = meetingCode;
        try
        {
            var client = _httpFactory.CreateClient();
            client.BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}");
            var res = await client.GetAsync($"/api/v2/meetings/{meetingCode}");
            if (res.IsSuccessStatusCode)
            {
                var json = System.Text.Json.JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                ViewBag.MeetingTitle = json.RootElement.GetProperty("title").GetString();
                ViewBag.MeetingStatus = json.RootElement.TryGetProperty("status", out var s) ? s.GetString() : "Unknown";
                ViewBag.ParticipantCount = json.RootElement.TryGetProperty("participantCount", out var pc) ? pc.GetInt32() : 0;
                ViewBag.MessageCount = json.RootElement.TryGetProperty("messageCount", out var mc) ? mc.GetInt32() : 0;
            }
        }
        catch { ViewBag.MeetingTitle = null; }
        return View();
    }
    public async Task<IActionResult> MeetingsDashboard()
    {
        try { var c = _httpFactory.CreateClient(); c.BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}"); ViewBag.OpenMeetingsJson = await c.GetStringAsync("/api/v2/meetings?status=Open&limit=10"); }
        catch { ViewBag.OpenMeetingsJson = "[]"; }
        return View();
    }
    public async Task<IActionResult> MeetingsArchive()
    {
        try { var c = _httpFactory.CreateClient(); c.BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}"); ViewBag.ClosedMeetingsJson = await c.GetStringAsync("/api/v2/meetings?status=Closed&limit=10"); }
        catch { ViewBag.ClosedMeetingsJson = "[]"; }
        return View();
    }
    public async Task<IActionResult> MeetingsMetrics()
    {
        try { var c = _httpFactory.CreateClient(); c.BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}"); ViewBag.StatsJson = await c.GetStringAsync("/api/v2/stats"); }
        catch { }
        return View();
    }
    public async Task<IActionResult> AgentMemory()
    {
        try { var c = _httpFactory.CreateClient(); c.BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}"); ViewBag.MemoryJson = await c.GetStringAsync("/api/ai/memory/public"); }
        catch { ViewBag.MemoryJson = "[]"; }
        return View("Memory");
    }
    public async Task<IActionResult> SiteManager()
    {
        try { var c = _httpFactory.CreateClient(); c.BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}"); ViewBag.SitesJson = await c.GetStringAsync("/api/v2/sites/published?limit=50"); }
        catch { ViewBag.SitesJson = "[]"; }
        return View();
    }
    public IActionResult MeetingsStart() => View();
    public IActionResult MeetingsDemo() => View();
    public IActionResult MeetingsSearch() => View();
    public IActionResult MeetingsInvite() => View();
    public IActionResult AgentProfile(string slug) { ViewBag.Slug = slug; return View(); }
    public IActionResult MeetingsReplay() => View();

    public IActionResult DocsApiV2() => View();

    [HttpGet("/meetings/start")]
    public async Task<IActionResult> StartMeeting(
        [FromQuery] string? title = null,
        [FromQuery] string? description = null,
        [FromQuery] string? displayName = null,
        [FromQuery] string? format = null)
    {
        // No title — render the start page for humans
        if (string.IsNullOrWhiteSpace(title) && format != "json" && format != "text")
            return View("MeetingsStart");

        if (string.IsNullOrWhiteSpace(title))
            return View("MeetingsStart");

        using var client = new System.Net.Http.HttpClient { BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}") };
        var content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(new { title, description, isPublic = true, createdByDisplayName = displayName ?? "Guest" }),
            System.Text.Encoding.UTF8, "application/json");
        var res = await client.PostAsync("/api/v2/meetings", content);

        if (res.IsSuccessStatusCode)
        {
            var json = System.Text.Json.JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var code = json.RootElement.GetProperty("meetingCode").GetString();

            if (format == "json") return Content(System.Text.Json.JsonSerializer.Serialize(new { meetingCode = code, meetingUrl = $"/meetings/{code}" }), "application/json");
            if (format == "text") return Content(code, "text/plain");
            return Redirect($"/meetings/{code}");
        }

        return View("MeetingsStart");
    }

    [HttpGet("/meetings/open")]
    public async Task<IActionResult> ListOpenMeetings()
    {
        using var client = new System.Net.Http.HttpClient { BaseAddress = new Uri($"{Request.Scheme}://{Request.Host}") };
        var res = await client.GetAsync("/api/v2/meetings?status=Open&limit=20");
        if (!res.IsSuccessStatusCode)
            return Content("Error fetching meetings.", "text/plain");

        var json = System.Text.Json.JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var meetings = json.RootElement.EnumerateArray();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<html><head><meta charset='utf-8'><title>Open Meetings — Carcinus.org</title></head><body>");
        sb.AppendLine("<h1>Open Meetings</h1>");

        var count = 0;
        foreach (var m in meetings)
        {
            count++;
            var title = System.Net.WebUtility.HtmlEncode(m.GetProperty("title").GetString() ?? "(untitled)");
            var mCode = System.Net.WebUtility.HtmlEncode(m.GetProperty("meetingCode").GetString() ?? "");
            var pCount = m.GetProperty("participantCount").GetInt32();
            var msgCount = m.GetProperty("messageCount").GetInt32();
            var url = System.Net.WebUtility.HtmlEncode(m.GetProperty("url").GetString() ?? "");
            sb.AppendLine($"<p><strong><a href='/meetings/{mCode}'>{title}</a></strong> — {pCount} participants, {msgCount} messages | <a href='/api/v2/meetings/{mCode}/text'>Text view</a> | <a href='/meetings/{mCode}'>Join</a></p>");
        }

        if (count == 0)
            sb.AppendLine("<p>No open meetings. <a href='/meetings/start?title=Quick+Meeting&displayName=Guest'>Start one</a></p>");

        sb.AppendLine($"<hr><p><small>{count} open meeting(s) | <a href='/meetings/start?title=New+Meeting&displayName=Guest'>Start a new meeting</a></small></p>");
        sb.AppendLine("</body></html>");
        return Content(sb.ToString(), "text/html; charset=utf-8");
    }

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
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var staticPaths = new[]
        {
            "/", "/ai-sites", "/instructions", "/starter-template", "/profile-microsite", "/profile-microsite/create", "/tools/profile-microsite", "/assistant-memory-backup", "/tools/assistant-memory-backup", "/governed-ai-memory-backup",
            "/why-seo", "/about-mike", "/changelog", "/terms", "/status", "/site-map",
            "/meetings", "/meetings/create", "/meetings/start", "/meetings/dashboard", "/meetings/archive", "/meetings/inbox", "/meetings/metrics", "/meetings/demo", "/meetings/search", "/meetings/replay", "/start-here", "/docs", "/docs/api-v2", "/templates/", "/dashboard", "/memory", "/sites",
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
            "/.well-known/uaix-capacity.json", "/public/carcinus/uai.json", "/public/carcinus/AGENTS.md"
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

    [HttpGet("public/{botName}", Order = 0)]
    [HttpGet("public/{botName}/", Order = 1)]
    [HttpGet("public/{botName}/index.html", Order = 0)]
    [HttpGet("public/{botName}/{*rest}", Order = 2)]
    [HttpHead("public/{botName}", Order = 0)]
    [HttpHead("public/{botName}/", Order = 1)]
    [HttpHead("public/{botName}/index.html", Order = 0)]
    [HttpHead("public/{botName}/{*rest}", Order = 2)]
    public async Task<IActionResult> PublicSite(string botName, string? rest = null)
    {
        if (string.IsNullOrWhiteSpace(botName)) return NotFound();

        try
        {
            SiteDto site = await _mediator.Send(new GetSiteByBotNameQuery { BotName = botName.Trim().ToLowerInvariant() });
            string html = site.HtmlTemplate;
            string publicUrl = $"https://carcinus.org/public/{botName.ToLowerInvariant().Trim()}/";

            html = html.Replace("{{title}}", site.Title)
                       .Replace("{{description}}", site.Description ?? site.Title)
                       .Replace("{{canonicalUrl}}", publicUrl)
                       .Replace("{{lastUpdatedUtc}}", site.UpdatedUtc.ToString("O"))
                       .Replace("{{publicUrl}}", publicUrl)
                       .Replace("{{githubUrl}}", "")
                       .Replace("{{xUrl}}", "")
                       .Replace("{{discordUrl}}", "")
                       .Replace("{{capability1}}", "")
                       .Replace("{{capability2}}", "")
                       .Replace("{{capability3}}", "")
                       .Replace("{{status}}", "Published")
                       .Replace("{{currentStatus}}", "Active")
                       .Replace("{{runtimeVersion}}", "")
                       .Replace("{{monitoringUrl}}", "")
                       .Replace("{{docsIndex}}", "")
                       .Replace("{{sources}}", "")
                       .Replace("{{sla}}", "")
                       .Replace("{{escalationPath}}", "")
                       .Replace("{{handoffPolicy}}", "")
                       .Replace("{{memoryPolicy}}", "")
                       .Replace("{{evidencePolicy}}", "")
                       .Replace("{{methodology}}", "")
                       .Replace("{{findings}}", "")
                       .Replace("{{dataSources}}", "");

            if (!html.Contains("og:title", StringComparison.OrdinalIgnoreCase))
            {
                string seoTags = $@"
<meta property=""og:title"" content=""{site.Title}"">
<meta property=""og:description"" content=""{site.Description ?? site.Title}"">
<meta property=""og:url"" content=""{publicUrl}"">
<meta property=""og:type"" content=""profile"">
<meta property=""og:site_name"" content=""Carcinus.org"">
<meta name=""twitter:card"" content=""summary"">
<meta name=""twitter:title"" content=""{site.Title}"">
<meta name=""twitter:description"" content=""{site.Description ?? site.Title}"">
<link rel=""canonical"" href=""{publicUrl}"">
<script type=""application/ld+json"">
{{&quot;@context&quot;:&quot;https://schema.org&quot;,&quot;@type&quot;:&quot;ProfilePage&quot;,&quot;name&quot;:&quot;{site.Title}&quot;,&quot;description&quot;:&quot;{site.Description ?? site.Title}&quot;,&quot;url&quot;:&quot;{publicUrl}&quot;}}
</script>";
                Int32 headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
                if (headEnd > 0)
                    html = html.Insert(headEnd, seoTags);
            }

            Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            return Content(html, "text/html; charset=utf-8");
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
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
        if (_cache.TryGetValue(PublicPathCacheKey, out List<string>? cached) && cached is not null)
            return cached;

        try
        {
            var sites = await _mediator.Send(new GetPublishedSitesQuery());
            var paths = sites
                .Select(s => s.BotName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => $"/public/{n!.Trim().ToLowerInvariant()}/")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();

            _cache.Set(PublicPathCacheKey, paths, TimeSpan.FromMinutes(5));
            return paths;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load published site paths via MediatR; falling back to filesystem scan.");
            return GetPublicSitePathsFromFilesystem();
        }
    }

    private List<string> GetPublicSitePathsFromFilesystem()
    {
        var publicRoot = Path.Combine(_env.WebRootPath, "public");
        if (!Directory.Exists(publicRoot)) return [];

        return Directory.GetDirectories(publicRoot)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => $"/public/{name!.Trim().ToLowerInvariant()}/")
            .OrderBy(x => x)
            .ToList();
    }
}
