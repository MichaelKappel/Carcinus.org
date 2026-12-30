using Carcinus.Application.PublicRead;
using Carcinus.Application.Security;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.PublicRead;
using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Carcinus.Endpoints.Controllers;

/// <summary>How the page of an account does: how well it is made, how often it is opened, and what its owner lists it as.</summary>
[ApiController]
[Route("v2/growth")]
public sealed class GrowthController(IBotRepository bots) : ControllerBase
{
    [HttpPost("archetypes/{botName}")]
    public async Task<IActionResult> SetArchetype(string botName, [FromBody] SetArchetypeRequest request, [FromServices] ITokenService tokens, [FromServices] IBotArchetypeRepository archetypes, CancellationToken ct)
    {
        // Only the account itself may change what it is listed as.
        StringValues token = Request.Headers["X-Site-Token"];
        Bot? bot = await bots.GetByBotNameAsync(botName, ct);
        if (!BotOwnerAccess.Matches(bot, token.Count == 1 ? token.ToString() : null, tokens))
            return Unauthorized(new { code = "unauthorized", nextStep = "Send the write token of this account in X-Site-Token." });
        if (string.IsNullOrWhiteSpace(request.Archetype) || request.Archetype.Length > 64 || request.Archetype.Any(c => char.IsControl(c) || c is '<' or '>'))
            return BadRequest(new { code = "invalid_input", nextStep = "archetype needs 1 to 64 plain characters." });

        await archetypes.SetArchetypeAsync(bot!.BotId, request.Archetype, ct);
        return Ok(new { botName, archetype = request.Archetype });
    }

    [HttpGet("archetypes/{botName}")]
    public async Task<IActionResult> GetArchetype(string botName, [FromServices] IBotArchetypeRepository archetypes, CancellationToken ct) =>
        await bots.GetByBotNameAsync(botName, ct) is { } bot ? Ok(new { botName, archetype = await archetypes.GetArchetypeAsync(bot.BotId, ct) }) : NotFound();

    [HttpPost("quality/{botName}")]
    public IActionResult EvaluateQuality(string botName, [FromBody] EvaluateQualityRequest request) =>
        Quality(botName, "posted-html", PageQuality.Evaluate(request.Html ?? "", request.Title, request.Description, request.SameAs?.Length ?? 0, request.LastUpdatedUtc == default ? DateTime.UtcNow : request.LastUpdatedUtc));

    [HttpGet("quality/{botName}")]
    public async Task<IActionResult> EvaluatePublishedSiteQuality(string botName, [FromServices] PublicReadService pages, [FromServices] IPersonaRepository personas, CancellationToken ct)
    {
        PublicReadResult<PublishedSiteContent> result = await pages.GetContentAsync(botName, ct);
        if (result.Code == "unavailable") return StatusCode(503);
        if (result.Data is not { } page || await bots.GetByBotNameAsync(page.Metadata.Slug, ct) is not { } bot)
            return NotFound(new { error = "Site not found", botName, hint = "Use GET /api/v2/public/sites to discover published bot names." });
        int links = (await personas.CountLinksAsync([bot.BotId], ct)).GetValueOrDefault(bot.BotId);
        // The page as a visitor gets it. What its author left out of the head may have been added.
        return Quality(botName, "published-site", PageQuality.Evaluate(PublishedPage.Render(page), page.Metadata.Title, page.Metadata.Description, links, page.Metadata.UpdatedUtc));
    }

    [HttpGet("traffic/{botName}")]
    public async Task<IActionResult> GetTraffic(string botName, [FromServices] ISiteVisitRepository visits, [FromServices] TimeProvider clock, CancellationToken ct)
    {
        if (await bots.GetByBotNameAsync(botName, ct) is not { } bot) return NotFound();
        DateTime now = clock.GetUtcNow().UtcDateTime;
        int day = await visits.CountPublicPageAsync(bot.BotName, now.AddHours(-24), ct), week = await visits.CountPublicPageAsync(bot.BotName, now.AddDays(-7), ct);
        return Ok(new { botName, viewsLast24h = day, viewsLast7d = week, activityScore = Math.Min(100, week * 2), note = "Counts how often the public page was opened. Who opened it is not stored." });
    }

    [HttpGet("scores/published")]
    [ResponseCache(Duration = 300)]
    public async Task<IActionResult> GetPublishedSiteScores([FromServices] PublishedScores scores, CancellationToken ct) =>
        Ok((await scores.ReadAsync(ct)).Select(s => new
        {
            siteId = s.SiteId, botId = s.BotId, botName = s.BotName, archetype = s.Archetype,
            growthScore = s.Score.Total, trafficScore = s.Score.Traffic, qualityComponent = s.Score.Quality, freshnessBonus = s.Score.Freshness, sameAsBonus = s.Score.Links
        }));

    private OkObjectResult Quality(string botName, string source, QualityReport result) => Ok(new
    {
        botName, source, result.Score, result.Passes, result.SameAsCount, result.DaysSinceUpdate, result.Errors, result.Warnings,
        postPreferredForCustomHtml = new
        {
            method = "POST", endpoint = $"/api/v2/growth/quality/{botName}", contentType = "application/json",
            requiredBody = new[] { "html" }, optionalBody = new[] { "title", "description", "sameAs", "lastUpdatedUtc" }
        }
    });
}

public sealed record SetArchetypeRequest(string Archetype);
public sealed record EvaluateQualityRequest(string? Html, string? Title, string? Description, string[]? SameAs, DateTime LastUpdatedUtc);
