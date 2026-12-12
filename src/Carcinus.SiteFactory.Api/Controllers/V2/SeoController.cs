using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[Route("v2/seo")]
public sealed class SeoController : ControllerBase
{
    private readonly SeoMetadataService _seo;

    public SeoController(SeoMetadataService seo) => _seo = seo;

    [HttpPost("validate")]
    public IActionResult Validate([FromBody] SeoValidationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Html))
            return BadRequest(new { error = "HTML content is required." });

        var result = _seo.ValidateHtml(request.Html);
        return Ok(result);
    }

    [HttpGet("score")]
    public IActionResult GetSeoScore([FromQuery] string url)
    {
        return Ok(new
        {
            checklist = new[]
            {
                new { item = "Title tag", critical = true },
                new { item = "Meta description", critical = true },
                new { item = "JSON-LD schema", critical = true },
                new { item = "Canonical URL", critical = true },
                new { item = "OpenGraph tags", critical = false },
                new { item = "Twitter Card", critical = false }
            }
        });
    }
}

public sealed record SeoValidationRequest(string Html);
