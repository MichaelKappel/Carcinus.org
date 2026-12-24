using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.SiteFactory.Api.Controllers;
[ApiController]
public class DiscoveryController : ControllerBase
{
    [HttpGet(".well-known/carcinus-ai.json")]
    public IActionResult GetCarcinusAi() => Ok(new { name = "Carcinus.org", operations = "/v2/public/operations", publicWeb = PublicReadService.ParseOrigin(HttpContext.RequestServices.GetService<IConfiguration>()?["Web:BaseUrl"]).Value.AbsoluteUri, remoteMcp = Carcinus.Application.Discovery.RemoteMcp.Describe });
    [HttpGet("mcp/manifest.json")]
    public IActionResult GetMcpManifest() => Ok(new { kind = "descriptive_catalog", operations = "/v2/public/operations", remoteMcp = Carcinus.Application.Discovery.RemoteMcp.Describe });
    [HttpGet("public/{slug}/mcp.json")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetPersonaMcp(string slug, [FromServices] PublicReadService service, CancellationToken ct)
    {
        var result = await service.GetSiteAsync(slug, ct);
        if (result.Code == "unavailable") return StatusCode(503);
        if (result.Data is not { } site) return NotFound();
        return Ok(new { kind = "descriptive_catalog", publicProfile = site.PublicUrl, operations = "/v2/public/operations", remoteMcp = Carcinus.Application.Discovery.RemoteMcp.Describe });
    }
}
