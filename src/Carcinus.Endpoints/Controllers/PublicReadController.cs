using Carcinus.Infrastructure.PublicRead;
using System.Text.Json;
using Carcinus.Application.Discovery;
using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route(PublicReadCatalog.Route)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicReadController(PublicReadService service) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpGet("operations")]
    [HttpHead("operations")]
    public IActionResult Operations() => new JsonResult(PublicReadCatalog.Describe(), Json);

    private bool WebSurface => HttpContext.Items.ContainsKey("Carcinus.WebSurface");

    [HttpGet("capabilities")]
    [HttpHead("capabilities")]
    public IActionResult Capabilities() => new JsonResult(CapabilityAdoption.Describe(WebSurface), Json);

    [HttpGet("assess")]
    [HttpHead("assess")]
    public IActionResult Assess([FromQuery] string? operation, [FromQuery(Name = "ability")] string[]? abilities)
    {
        AdoptionAssessment result = CapabilityAdoption.Assess(WebSurface, operation, abilities ?? []);
        return new JsonResult(result, Json) { StatusCode = result.Code switch { "invalid_input" => 400, "unknown_operation" => 404, _ => 200 } };
    }

    [HttpGet(PublicReadCatalog.SitesPath)]
    [HttpHead(PublicReadCatalog.SitesPath)]
    public async Task<IActionResult> ListSites(CancellationToken ct, [FromQuery] int offset = 0, [FromQuery] int limit = PublicReadCatalog.DefaultPageSize) =>
        Respond(await service.ListSitesAsync(offset, limit, ct));

    [HttpGet(PublicReadCatalog.SitePath)]
    [HttpHead(PublicReadCatalog.SitePath)]
    public async Task<IActionResult> GetSite(string slug, CancellationToken ct) => Respond(await service.GetSiteAsync(slug, ct));

    [HttpGet(PublicReadCatalog.TemplatesPath)]
    [HttpHead(PublicReadCatalog.TemplatesPath)]
    public async Task<IActionResult> ListTemplates(CancellationToken ct) => Respond(await service.ListTemplatesAsync(ct));

    private static JsonResult Respond<T>(PublicReadResult<T> result) where T : class => new(result, Json)
    {
        StatusCode = result.Code switch { "retrieved" => 200, "invalid_input" => 400, "not_found" => 404, "unavailable" => 503, _ => 500 }
    };
}
