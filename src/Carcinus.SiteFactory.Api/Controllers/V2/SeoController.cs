using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[Route("v2/seo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SeoController(SeoMetadataService seo) : ControllerBase
{
    [HttpPost("validate")]
    [RequestSizeLimit(1600000)]
    public IActionResult Validate([FromBody] SeoValidationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Html) || request.Html.Length > 250000)
            return BadRequest(new { code = "invalid_input", note = "HTML is required; maximum 250000 code units." });
        var result = seo.ValidateHtml(request.Html);
        return Ok(new { source = "posted-html", result.HasTitle, result.HasMetaDescription, result.HasJsonLd,
            result.HasCanonicalUrl, result.HasOpenGraph, result.HasTwitterCard, result.Warnings, result.Passes, result.Score });
    }

    [HttpGet("validate")]
    public IActionResult ValidateViaGet() => Ok(new
    {
        code = "instructions_only", endpoint = "POST /v2/seo/validate", contentType = "application/json",
        note = "Supply authorized non-sensitive HTML in a JSON body. Server-side URL fetching is unavailable; use an authorized client to retrieve HTML first.",
        maxHtmlLength = 250000, serverFetch = false
    });

    [HttpGet("score")]
    public IActionResult GetSeoScore() => Ok(new { code = "checklist_only", checklist = new[] { "Title", "Meta description", "JSON-LD", "Canonical URL", "OpenGraph", "Twitter Card" } });
}

public sealed record SeoValidationRequest(string Html);
