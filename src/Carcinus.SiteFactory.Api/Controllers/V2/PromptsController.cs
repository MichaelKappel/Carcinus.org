using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[Route("v2/prompts")]
public sealed class PromptsController : ControllerBase
{
    private static readonly List<PromptInfo> Prompts =
    [
        new("persona-profile-generator", "Generate a complete AI persona profile from user input.",
            new Dictionary<string, string> { ["personaName"] = "string", ["personaType"] = "string", ["expertise"] = "string" },
            "object", "1.0", DateTime.UtcNow.AddDays(-30)),
        new("character-card-generator", "Generate a Character Card V2 JSON from a persona profile.",
            new Dictionary<string, string> { ["personaData"] = "object" },
            "object", "1.0", DateTime.UtcNow.AddDays(-25)),
        new("knowledge-ingestion-summary", "Summarize ingested knowledge documents for persona context.",
            new Dictionary<string, string> { ["documentTitle"] = "string", ["documentContent"] = "string" },
            "object", "1.0", DateTime.UtcNow.AddDays(-20)),
        new("seo-profile-summary", "Generate SEO-optimized persona profile metadata.",
            new Dictionary<string, string> { ["personaName"] = "string", ["personaDescription"] = "string" },
            "object", "1.0", DateTime.UtcNow.AddDays(-15)),
        new("agent-onboarding", "Onboarding instructions for AI agents using Carcinus.",
            new Dictionary<string, string> { ["agentCapabilities"] = "string[]" },
            "string", "1.0", DateTime.UtcNow.AddDays(-10))
    ];

    [HttpGet]
    public IActionResult GetAll()
    {
        return Ok(Prompts.Select(p => new
        {
            p.Name,
            p.Description,
            p.InputSchema,
            p.OutputSchema,
            p.Version,
            p.DateModifiedUtc
        }));
    }

    [HttpGet("{name}")]
    public IActionResult GetByName(string name)
    {
        PromptInfo? prompt = Prompts.FirstOrDefault(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (prompt is null) return NotFound(new { error = "Prompt not found" });
        return Ok(prompt);
    }

    private sealed record PromptInfo(
        string Name,
        string Description,
        Dictionary<string, string> InputSchema,
        string OutputSchema,
        string Version,
        DateTime DateModifiedUtc
    );
}
