using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;

namespace Carcinus.Web.Controllers.Api;

[ApiController]
public class HealthController : ControllerBase
{
    private readonly SiteFactoryDbContext _siteDb;
    private readonly GrowthDbContext _growthDb;

    public HealthController(SiteFactoryDbContext siteDb, GrowthDbContext growthDb)
    {
        _siteDb = siteDb;
        _growthDb = growthDb;
    }

    [HttpGet("health")]
    public async Task<IActionResult> GetHealth()
    {
        Dictionary<string, object> checks = new();
        Boolean healthy = true;
        DateTime utcNow = DateTime.UtcNow;

        try { await _siteDb.Database.ExecuteSqlRawAsync("SELECT 1"); checks["siteDatabase"] = "connected"; }
        catch (Exception ex) { checks["siteDatabase"] = new { status = "error", message = ex.Message }; healthy = false; }

        try { await _growthDb.Database.ExecuteSqlRawAsync("SELECT 1"); checks["growthDatabase"] = "connected"; }
        catch (Exception ex) { checks["growthDatabase"] = new { status = "error", message = ex.Message }; healthy = false; }

        Int32 botCount = 0;
        Int32 publishedCount = 0;
        try
        {
            botCount = await _siteDb.Bots.CountAsync();
            publishedCount = await _siteDb.Sites.CountAsync(s => s.IsPublished);
            checks["botCount"] = botCount;
            checks["publishedBotCount"] = publishedCount;
        }
        catch (Exception ex)
        {
            checks["botCount"] = new { status = "error", message = ex.Message };
            healthy = false;
        }

        Dictionary<string, object> routes = new()
        {
            ["home"] = "/",
            ["sites"] = "/sites",
            ["dashboard"] = "/dashboard",
            ["templates"] = "/templates/",
            ["docs"] = "/docs",
            ["apiHealth"] = "/api/health",
            ["apiPublished"] = "/api/v2/sites/published",
            ["discovery"] = "/.well-known/ai-agent.json",
            ["openapi"] = "/.well-known/openapi.json",
            ["sitemap"] = "/sitemap.xml",
            ["robots"] = "/robots.txt",
            ["llms"] = "/llms.txt"
        };

        return Ok(new
        {
            status = healthy ? "Healthy" : "Degraded",
            version = "3.1",
            timestampUtc = utcNow.ToString("O"),
            runtime = $".NET {Environment.Version}",
            statistics = new { totalBots = botCount, publishedBots = publishedCount },
            publicRoutes = routes,
            checks
        });
    }

    [HttpGet("diagnostics/bots")]
    public async Task<IActionResult> GetBotDiagnostics()
    {
        List<Site> allSites = await _siteDb.Sites.Include(s => s.Bot).ToListAsync();
        List<object> report = new();

        foreach (Site site in allSites)
        {
            String botName = site.Bot?.BotName ?? "unknown";
            String issues = "";

            if (!site.IsPublished) issues += "unpublished ";
            if (String.IsNullOrWhiteSpace(site.Title)) issues += "missing-title ";
            if (String.IsNullOrWhiteSpace(site.HtmlTemplate)) issues += "missing-template ";
            if (site.HtmlTemplate?.Contains("{{title}}") == true)
            {
                String rendered = site.HtmlTemplate
                    .Replace("{{title}}", site.Title)
                    .Replace("{{description}}", site.Description ?? "");
                if (rendered.Contains("{{title}}"))
                    issues += "unfilled-placeholders ";
            }
            if (String.IsNullOrWhiteSpace(site.Description)) issues += "missing-description ";

            report.Add(new
            {
                botName,
                siteId = site.SiteId,
                isPublished = site.IsPublished,
                hasTitle = !String.IsNullOrWhiteSpace(site.Title),
                hasDescription = !String.IsNullOrWhiteSpace(site.Description),
                hasTemplate = !String.IsNullOrWhiteSpace(site.HtmlTemplate),
                templateSize = site.HtmlTemplate?.Length ?? 0,
                lastUpdated = site.UpdatedUtc.ToString("O"),
                version = site.Version,
                issues = String.IsNullOrWhiteSpace(issues) ? "none" : issues.Trim()
            });
        }

        return Ok(new
        {
            totalBots = allSites.Count,
            publishedBots = allSites.Count(s => s.IsPublished),
            withPlaceholders = allSites.Count(s => s.HtmlTemplate?.Contains("{{title}}") == true),
            withMissingTitle = allSites.Count(s => string.IsNullOrWhiteSpace(s.Title)),
            report,
            generatedUtc = DateTime.UtcNow.ToString("O")
        });
    }

    [HttpGet("diagnostics/meetings")]
    public async Task<IActionResult> GetMeetingDiagnostics()
    {
        Int32 total = await _siteDb.Meetings.CountAsync();
        Int32 open = await _siteDb.Meetings.CountAsync(m => m.Status == "Open");
        Int32 closed = await _siteDb.Meetings.CountAsync(m => m.Status == "Closed");
        Int32 messages = await _siteDb.MeetingMessages.CountAsync();
        Int32 participants = await _siteDb.MeetingParticipants.CountAsync();

        return Ok(new
        {
            totalMeetings = total,
            openMeetings = open,
            closedMeetings = closed,
            totalMessages = messages,
            totalParticipants = participants,
            capabilityStatus = total > 0 ? "active" : "ready",
            generatedUtc = DateTime.UtcNow.ToString("O")
        });
    }
}
