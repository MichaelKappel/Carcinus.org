using System.Text.Json;
using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Carcinus.Web.Controllers.Api;

[ApiController]
public class DiscoveryController : ControllerBase
{
    private readonly IConfiguration _config;

    public DiscoveryController(IConfiguration config) => _config = config;

    [HttpGet(".well-known/carcinus-ai.json")]
    public IActionResult GetCarcinusAi()
    {
        string baseUrl = PublicReadService.ParseOrigin(_config["Web:BaseUrl"]).Value.GetLeftPart(UriPartial.Authority);
        return Ok(new
        {
            name = "Carcinus.org",
            version = Carcinus.Web.SiteRelease.Version,
            description = "AI Persona Hosting Platform — Character Cards, JSON-LD, Knowledge Bases, Agent Discovery",
            baseUrl,
            endpoints = new
            {
                api = $"{baseUrl}/api",
                health = $"{baseUrl}/api/health",
                docs = $"{baseUrl}/docs",
                openApi = $"{baseUrl}/.well-known/openapi.json",
                personaApi = $"{baseUrl}/api/v2/personas",
                knowledgeApi = $"{baseUrl}/api/v2/personas/{{slug}}/knowledge",
                characterCardExport = $"{baseUrl}/api/v2/personas/{{slug}}/exports/character-card-v2",
                mcpManifest = $"{baseUrl}/mcp/manifest.json",
                publicReadOperations = "/api/v2/public/operations",
                publicReadGuide = "/ai/public-read.html",
                collaborationOperations = "/api/v2/collaboration/operations",
                adoption = "/api/v2/public/capabilities",
                htmlAgentAccess = "/agent-access",
                browserSiteTools = "/agent-access/site-tools",
                browserEvidenceRead = "/agent-access/evidence",
                browserEvidenceStore = "/agent-access/evidence/store",
                llmsTxt = $"{baseUrl}/llms.txt"
            },
            capabilities = new[]
            {
                "persona-hosting", "character-card-v2", "jsonld-semantic-data",
                "knowledge-base-attachment", "content-negotiation", "mcp-discovery",
                "agent-read-optimized", "seo-built-in", "owner-scoped-collaboration-source"
            },
            authentication = new
            {
                type = "write-token",
                description = "Write tokens are required for documented owned mutations. Only explicitly public projections are intended for anonymous access; other routes require separate review."
            },
            rateLimit = new
            {
                mutationsPerMinute = 20,
                readsUnlimited = false
            }
        });
    }

    [HttpGet("mcp/manifest.json")]
    public IActionResult GetMcpManifest()
    {
        // Metadata over plain HTTP. The server itself answers POST /mcp.
        return Ok(new
        {
            name = "Carcinus.org",
            kind = "descriptive_catalog",
            remoteMcp = Carcinus.Application.Discovery.RemoteMcp.Describe,
            localStdio = new { registeredInSource = true, runtimeVerified = false },
            publicRead = PublicReadCatalog.Describe(),
            operationCatalog = "/api/v2/public/operations"
        });
    }

    [HttpGet("public/{slug}/mcp.json")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetPersonaMcp(string slug, [FromServices] PublicReadService service, CancellationToken ct)
    {
        var result = await service.GetSiteAsync(slug, ct);
        if (result.Code == "unavailable") return StatusCode(503);
        if (result.Data is not { } site) return NotFound();
        return Ok(new { kind = "descriptive_catalog", publicProfile = site.PublicUrl, operations = "/api/v2/public/operations", remoteMcp = Carcinus.Application.Discovery.RemoteMcp.Describe, tool = new { name = "fetch", arguments = new { id = "agent:" + site.Slug } } });
    }
}
