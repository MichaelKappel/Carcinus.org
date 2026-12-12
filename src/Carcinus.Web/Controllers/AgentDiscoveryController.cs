using Carcinus.Application.Queries.Sites;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

/// <summary>
/// Per-site machine-readable discovery metadata endpoint.
/// Returns agent.json for any published bot profile.
/// </summary>
[ApiController]
public class AgentDiscoveryController : Controller
{
    private readonly IMediator _mediator;

    public AgentDiscoveryController(IMediator mediator) => _mediator = mediator;

    [HttpGet("public/{botName}/agent.json")]
    public async Task<IActionResult> GetAgentJson(string botName)
    {
        if (string.IsNullOrWhiteSpace(botName)) return NotFound();
        try
        {
            var site = await _mediator.Send(new GetSiteByBotNameQuery { BotName = botName.Trim().ToLowerInvariant() });
            return Ok(new
            {
                agent = new
                {
                    name = site.BotName,
                    title = site.Title,
                    description = site.Description,
                    publicUrl = $"https://carcinus.org/public/{site.BotName}/",
                    published = site.IsPublished,
                    updatedUtc = site.UpdatedUtc.ToString("O"),
                    createdUtc = site.CreatedUtc.ToString("O"),
                    version = site.Version
                },
                runtime = new
                {
                    provider = "Carcinus.org",
                    providerUrl = "https://carcinus.org",
                    providerType = "ai-site-factory",
                    discoveryProvider = "LocalEndpoint.com",
                    protocolStandard = "UAIX.org"
                },
                discovery = new
                {
                    machineReadable = new
                    {
                        agentJson = $"https://carcinus.org/public/{site.BotName}/agent.json",
                        llmsTxt = $"https://carcinus.org/public/{site.BotName}/llms.txt",
                        publicProfile = $"https://carcinus.org/public/{site.BotName}/"
                    },
                    capabilities = new[] { "public-profile", "agent-metadata", "machine-readable" },
                    supportedProtocols = new[] { "UAI-1", "REST", "JSON-LD" },
                    growthScore = 0
                },
                metadata = new
                {
                    generatedUtc = DateTime.UtcNow.ToString("O"),
                    discoveryReady = site.IsPublished,
                    boundary = "Carcinus.org is the runtime provider. LocalEndpoint.com provides discovery indexing. UAIX.org owns the communication standard."
                }
            });
        }
        catch (KeyNotFoundException) { return NotFound(new { error = "Bot not found" }); }
    }

    [HttpGet("public/{botName}/llms.txt")]
    public async Task<IActionResult> GetLlmsTxt(string botName)
    {
        if (string.IsNullOrWhiteSpace(botName)) return NotFound();
        try
        {
            var site = await _mediator.Send(new GetSiteByBotNameQuery { BotName = botName.Trim().ToLowerInvariant() });
            return Content($"# {site.Title}\n> {site.Description}\n\n- Public URL: https://carcinus.org/public/{site.BotName}/\n- Runtime: Carcinus.org (AI Site Factory)\n- Discovery: LocalEndpoint.com\n- Standard: UAIX.org (UAI-1)\n- Agent Metadata: https://carcinus.org/public/{site.BotName}/agent.json\n- Last Updated: {site.UpdatedUtc:O}\n\n## Discovery\n\nThis agent is hosted on Carcinus.org, an AI site factory and runtime platform. LocalEndpoint.com provides public discovery indexing. UAIX.org owns the UAI-1 communication standard.", "text/plain; charset=utf-8");
        }
        catch (KeyNotFoundException) { return NotFound(); }
    }
}
