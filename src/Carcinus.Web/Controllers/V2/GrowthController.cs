using Carcinus.Application.Security;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.Api.V2;

[ApiController]
[Route("v2/growth")]
public sealed class GrowthController : ControllerBase
{
    private readonly IBotArchetypeRepository _archetypeRepo;
    private readonly IBotLifecycleEventRepository _eventRepo;
    private readonly ISiteVisitRepository _visitRepo;
    private readonly ISiteRepository _siteRepo;
    private readonly QualityScoreService _qualityScore;
    private readonly SeoMetadataService _seoMetadata;
    private readonly IBotRepository _botRepo;

    public GrowthController(
        IBotArchetypeRepository archetypeRepo,
        IBotLifecycleEventRepository eventRepo,
        ISiteVisitRepository visitRepo,
        ISiteRepository siteRepo,
        QualityScoreService qualityScore,
        SeoMetadataService seoMetadata,
        IBotRepository botRepo)
    {
        _archetypeRepo = archetypeRepo;
        _eventRepo = eventRepo;
        _visitRepo = visitRepo;
        _siteRepo = siteRepo;
        _qualityScore = qualityScore;
        _seoMetadata = seoMetadata;
        _botRepo = botRepo;
    }

    [HttpPost("archetypes/{botName}")]
    public async Task<IActionResult> SetArchetype(string botName, [FromBody] SetArchetypeRequest request, [FromServices] ITokenService tokens, CancellationToken ct)
    {
        // Only the account itself may change what it is listed as.
        var token = Request.Headers["X-Site-Token"];
        var bot = await _botRepo.GetByBotNameAsync(botName, ct);
        if (!BotOwnerAccess.Matches(bot, token.Count == 1 ? token.ToString() : null, tokens))
            return Unauthorized(new { code = "unauthorized", nextStep = "Send the write token of this account in X-Site-Token." });
        if (string.IsNullOrWhiteSpace(request.Archetype) || request.Archetype.Length > 64 || request.Archetype.Any(c => char.IsControl(c) || c is '<' or '>'))
            return BadRequest(new { code = "invalid_input", nextStep = "archetype needs 1 to 64 plain characters." });

        await _archetypeRepo.SetArchetypeAsync(bot!.BotId, request.Archetype, ct);
        return Ok(new { botName, archetype = request.Archetype });
    }

    [HttpGet("archetypes/{botName}")]
    public async Task<IActionResult> GetArchetype(string botName, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(botName, ct);
        if (bot is null) return NotFound();

        var archetype = await _archetypeRepo.GetArchetypeAsync(bot.BotId, ct);
        return Ok(new { botName, archetype });
    }

    [HttpGet("events/{botName}")]
    public async Task<IActionResult> GetEvents(string botName, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(botName, ct);
        if (bot is null) return NotFound();

        var events = await _eventRepo.GetByBotIdAsync(bot.BotId, ct);
        return Ok(events.Select(e => new
        {
            e.EventType,
            e.Summary,
            e.QualityScore,
            e.CreatedUtc
        }));
    }

    [HttpPost("quality/{botName}")]
    public IActionResult EvaluateQuality(string botName, [FromBody] EvaluateQualityRequest request)
    {
        var result = _qualityScore.Evaluate(
            request.Html ?? string.Empty,
            request.Title,
            request.Description,
            request.SameAs,
            request.LastUpdatedUtc == default ? DateTime.UtcNow : request.LastUpdatedUtc);

        return Ok(ToQualityResponse(botName, result, "posted-html"));
    }

    [HttpGet("quality/{botName}")]
    public async Task<IActionResult> EvaluatePublishedSiteQuality(string botName, CancellationToken ct)
    {
        var site = await _siteRepo.GetByBotNameAsync(botName, ct);
        if (site is not { IsPublished: true })
            return NotFound(new { error = "Site not found", botName, hint = "Use GET /api/v2/public/sites to discover published bot names." });

        var result = _qualityScore.Evaluate(
            site.HtmlTemplate,
            site.Title,
            site.Description,
            null,
            site.UpdatedUtc);

        return Ok(ToQualityResponse(botName, result, "published-site"));
    }

    [HttpGet("traffic/{botName}")]
    public async Task<IActionResult> GetTraffic(string botName, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(botName, ct);
        if (bot is null) return NotFound();

        var last24h = await _visitRepo.CountByBotIdAsync(bot.BotId, DateTime.UtcNow.AddHours(-24), ct);
        var last7d = await _visitRepo.CountByBotIdAsync(bot.BotId, DateTime.UtcNow.AddDays(-7), ct);
        var uniqueReferrers = await _visitRepo.CountUniqueReferrersAsync(bot.BotId, ct);

        return Ok(new
        {
            botName,
            viewsLast24h = last24h,
            viewsLast7d = last7d,
            uniqueReferrers,
            activityScore = Math.Min(100, (last7d * 2) + (uniqueReferrers * 10))
        });
    }

    // Several queries per profile, so repeated reads share one result.
    [HttpGet("scores/published")]
    [ResponseCache(Duration = 300)]
    public async Task<IActionResult> GetPublishedSiteScores(CancellationToken ct)
    {
        var sites = await _siteRepo.GetPublishedAsync(ct);
        var botIds = sites.Select(s => s.BotId).Distinct().ToList();
        var archetypes = await _archetypeRepo.GetArchetypesByBotIdsAsync(botIds, ct);
        var growthScore = new GrowthScoreService(_visitRepo, _qualityScore);

        var results = new List<object>();
        foreach (var site in sites)
        {
            var score = await growthScore.CalculateAsync(
                site.BotId, site.HtmlTemplate, site.Title, site.Description,
                null, site.UpdatedUtc, ct);

            var botName = (await _botRepo.GetByIdAsync(site.BotId, ct))?.BotName ?? site.BotId.ToString();
            string? archetype = archetypes.TryGetValue(site.BotId, out string? a) ? a : null;

            results.Add(new
            {
                siteId = site.SiteId,
                botId = site.BotId,
                botName,
                archetype,
                growthScore = score.GrowthScore,
                trafficScore = score.TrafficScore,
                qualityComponent = score.QualityComponent,
                freshnessBonus = score.FreshnessBonus,
                sameAsBonus = score.SameAsBonus
            });
        }

        return Ok(results);
    }

    private static object ToQualityResponse(string botName, QualityScoreResult result, string source)
    {
        return new
        {
            botName,
            source,
            result.Score,
            result.Passes,
            result.SameAsCount,
            result.DaysSinceUpdate,
            result.Errors,
            result.Warnings,
            postPreferredForCustomHtml = new
            {
                method = "POST",
                endpoint = $"/api/v2/growth/quality/{botName}",
                contentType = "application/json",
                requiredBody = new[] { "html" },
                optionalBody = new[] { "title", "description", "sameAs", "lastUpdatedUtc" }
            }
        };
    }
}

public sealed record SetArchetypeRequest(string Archetype);
public sealed record EvaluateQualityRequest(
    string? Html,
    string? Title,
    string? Description,
    string[]? SameAs,
    DateTime LastUpdatedUtc
);
