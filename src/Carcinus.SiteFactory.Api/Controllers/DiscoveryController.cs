using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Carcinus.SiteFactory.Api.Controllers;

[ApiController]
public class DiscoveryController : ControllerBase
{
    private readonly IConfiguration _config;

    public DiscoveryController(IConfiguration config) => _config = config;

    [HttpGet(".well-known/carcinus-ai.json")]
    public IActionResult GetCarcinusAi()
    {
        string baseUrl = _config["Web:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
        return Ok(new
        {
            name = "Carcinus.org",
            version = "2.9",
            description = "AI Persona Hosting Platform — Character Cards, JSON-LD, Knowledge Bases, Agent Discovery",
            baseUrl,
            endpoints = new
            {
                api = $"{baseUrl}/api",
                health = $"{baseUrl}/api/health",
                docs = $"{baseUrl}/docs",
                openApi = $"{baseUrl}/openapi/v1.json",
                personaApi = $"{baseUrl}/api/v2/personas",
                knowledgeApi = $"{baseUrl}/api/v2/personas/{{slug}}/knowledge",
                characterCardExport = $"{baseUrl}/api/v2/personas/{{slug}}/exports/character-card-v2",
                mcpManifest = $"{baseUrl}/mcp/manifest.json",
                llmsTxt = $"{baseUrl}/llms.txt"
            },
            capabilities = new[]
            {
                "persona-hosting", "character-card-v2", "jsonld-semantic-data",
                "knowledge-base-attachment", "content-negotiation", "mcp-discovery",
                "agent-read-optimized", "seo-built-in", "webhook-notifications"
            },
            authentication = new
            {
                type = "write-token",
                description = "PBKDF2-hashed write tokens for mutation endpoints. Read endpoints are public."
            },
            rateLimit = new
            {
                mutationsPerMinute = 20,
                readsUnlimited = true
            }
        });
    }

    [HttpGet(".well-known/ai-plugin.json")]
    public IActionResult GetAiPlugin()
    {
        string baseUrl = _config["Web:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
        return Ok(new
        {
            schema_version = "v1",
            name_for_human = "Carcinus AI Persona Platform",
            name_for_model = "carcinus",
            description_for_human = "Create and manage AI personae with Character Card V2, JSON-LD, and knowledge bases.",
            description_for_model = "Host portable AI personas. Register bots, create personae, attach knowledge bases, export Character Card V2. Use /api/v2/personas for persona operations and /api/v2/personas/{slug}/knowledge for RAG queries.",
            auth = new { type = "none" },
            api = new { type = "openapi", url = $"{baseUrl}/openapi/v1.json" },
            logo_url = $"{baseUrl}/favicon.svg",
            contact_email = "carcinus.org@gmail.com",
            legal_info_url = $"{baseUrl}/terms"
        });
    }

    [HttpGet("mcp/manifest.json")]
    public IActionResult GetMcpManifest()
    {
        string baseUrl = _config["Web:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
        return Ok(new
        {
            protocolVersion = "2024-11-05",
            serverInfo = new
            {
                name = "Carcinus",
                version = "2.9.0"
            },
            capabilities = new
            {
                resources = new { listChanged = true },
                prompts = new { },
                tools = new { }
            },
            resources = new[]
            {
                new { uri = $"{baseUrl}/api/v2/personas", name = "List Personas", description = "List all published AI personae" },
                new { uri = $"{baseUrl}/llms.txt", name = "LLM Discovery", description = "Markdown summary for LLM consumption" },
                new { uri = $"{baseUrl}/api/v2/sites/published", name = "Published Sites", description = "List all published sites" },
                new { uri = $"{baseUrl}/sitemap.xml", name = "Sitemap", description = "XML sitemap for search engines" },
                new { uri = $"{baseUrl}/api/v2/growth/scores/published", name = "Growth Scores", description = "Growth and quality scores" }
            },
            prompts = new[]
            {
                new { name = "agent-onboarding", description = "AI agent onboarding instructions", uri = $"{baseUrl}/api/v2/prompts/agent-onboarding" },
                new { name = "persona-profile-generator", description = "Generate persona profiles", uri = $"{baseUrl}/api/v2/prompts/persona-profile-generator" }
            },
            authentication = new
            {
                type = "header",
                header = "X-Site-Token",
                description = "Write token for mutation endpoints"
            }
        });
    }

    [HttpGet("public/{slug}/mcp.json")]
    public IActionResult GetPersonaMcp(string slug)
    {
        string baseUrl = _config["Web:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
        JsonSerializerOptions opts = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        return Content(JsonSerializer.Serialize(new
        {
            protocolVersion = "2024-11-05",
            persona = new
            {
                slug,
                personaUrl = $"{baseUrl}/persona/{slug}",
                htmlUrl = $"{baseUrl}/public/{slug}/",
                characterCardUrl = $"{baseUrl}/api/v2/personas/{slug}/character-card"
            },
            resources = new[]
            {
                new { uri = $"{baseUrl}/api/v2/personas/{slug}", name = "Persona Profile", mimeType = "application/json" },
                new { uri = $"{baseUrl}/api/v2/personas/{slug}/character-card", name = "Character Card V2", mimeType = "application/json" },
                new { uri = $"{baseUrl}/api/v2/personas/{slug}/jsonld", name = "JSON-LD", mimeType = "application/ld+json" },
                new { uri = $"{baseUrl}/api/v2/personas/{slug}/knowledge/manifest", name = "Knowledge Manifest", mimeType = "application/json" },
                new { uri = $"{baseUrl}/api/v2/personas/{slug}/manifest", name = "Persona Manifest", mimeType = "application/json" }
            }
        }, opts), "application/json; charset=utf-8");
    }
}
