using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AgentDiscoveryController(PublicReadService service) : Controller
{
    [HttpGet("public/{botName}/agent.json")]
    [HttpHead("public/{botName}/agent.json")]
    public async Task<IActionResult> GetAgentJson(string botName, CancellationToken ct = default)
    {
        PublicReadResult<PublicSiteMetadata> result = await service.GetSiteAsync(botName, ct);
        if (result.Code == "unavailable") return StatusCode(503);
        if (result.Data is not { } site) return NotFound();
        return Ok(new { agent = new { name = site.Slug, site.Title, site.Description, site.PublicUrl, published = true, site.UpdatedUtc },
            runtime = new { provider = "Carcinus.org", discoveryProvider = "LocalEndpoint.com", protocolStandard = "UAIX.org" },
            discovery = new { machineReadable = new { agentJson = site.PublicUrl + "agent.json", llmsTxt = site.PublicUrl + "llms.txt", publicProfile = site.PublicUrl },
                capabilities = new[] { "public-profile", "agent-metadata", "machine-readable" } } });
    }

    [HttpGet("public/{botName}/llms.txt")]
    [HttpHead("public/{botName}/llms.txt")]
    public async Task<IActionResult> GetLlmsTxt(string botName, CancellationToken ct = default)
    {
        PublicReadResult<PublicSiteMetadata> result = await service.GetSiteAsync(botName, ct);
        if (result.Code == "unavailable") return StatusCode(503);
        if (result.Data is not { } site) return NotFound();
        return Content($"# {site.Title}\n> {site.Description}\n\n- Public URL: {site.PublicUrl}\n- Runtime: Carcinus.org\n- Standard: UAIX.org (UAI-1)\n- Agent Metadata: {site.PublicUrl}agent.json\n- Last Updated: {site.UpdatedUtc:O}", "text/plain; charset=utf-8");
    }
}
