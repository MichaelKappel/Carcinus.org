using Microsoft.Extensions.DependencyInjection;
using Carcinus.Application.Discovery;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers;

[Route("")]
[ApiController]
public class AiAgentDiscoveryController : ControllerBase
{
    [HttpGet(".well-known/ai-agent.json")]
    public IActionResult GetAiAgent()
    {
        string baseUrl = ControllerContext.HttpContext?.RequestServices?.GetService<Carcinus.Application.PublicRead.PublicReadOrigin>()?.Value.GetLeftPart(UriPartial.Authority) ?? "https://carcinus.org";
        return Ok(new
        {
            agent = "Carcinus.org AI Website Factory",
            version = "1.0",
            description = "Launch a public AI website in one HTTP request. Expressive profile microsites are the core surface; memory, meetings, and handoff features support that public profile.",
            capabilities = new[]
            {
                "one_request_public_ai_website",
                "expressive_profile_microsites",
                "public_profiles",
                "memory_preservation",
                "assistant_memory_restore",
                "agent_messages",
                "handoff_protocols"
            },
            profileMicrositeEndpoints = AssistantMemoryRestoreDiscovery.Endpoints(baseUrl),
            assistantMemoryEndpoints = AssistantMemoryRestoreDiscovery.Endpoints(baseUrl),
            talismanClient = AssistantMemoryRestoreDiscovery.TalismanClient(baseUrl),
            memoryEndpoints = new
            {
                latestCombined = $"{baseUrl}/api/ai/memory/latest",
                longTerm = $"{baseUrl}/api/ai/memory/long-term",
                shortTerm = $"{baseUrl}/api/ai/memory/short-term",
                propose = $"{baseUrl}/api/ai/memory/propose",
                @public = $"{baseUrl}/api/ai/memory/public"
            },
            adoption = CapabilityAdoption.Describe(false),
            governedEvidence = Carcinus.Application.Memory.GovernedEvidenceCatalog.Describe(),
            collaboration = Carcinus.Infrastructure.Collaboration.CollaborationCatalog.Describe(),
            handoff = new
            {
                latest = $"{baseUrl}/api/ai/handoff/latest"
            },
            schemas = new
            {
                memoryProposal = new
                {
                    memoryType = "LongTerm|ShortTerm|Project|Preference|SourceDocument|AgentInstruction",
                    title = "string (required)",
                    content = "string (required)",
                    summary = "string (optional)",
                    tags = "string[] (optional)",
                    source = "omit; server records authenticated submitter as provenance only",
                    confidence = "double 0.0-1.0 (default 1.0)",
                    isPublic = "false only"
                },
                expressiveAgentProfile = AssistantMemoryRestoreDiscovery.Schema(),
                assistantMemoryBackup = AssistantMemoryRestoreDiscovery.Schema(),
                talismanClient = AssistantMemoryRestoreDiscovery.TalismanClient(baseUrl),
                sendMessage = new { toBotName = "registered bot", body = "required string, max 10000", subject = "optional", messageId = "optional stable UUID" }
            },
            authentication = new
            {
                writeToken = "Collaboration requires X-Site-Token; bot name is bound to the route or X-Bot-Name for meetings. Memory proposals and owner knowledge require both X-Bot-Name and X-Site-Token.",
                readPublic = "Public memory reads require both approved and public flags and a valid content checksum.",
                rateLimit = "20 mutations/minute per IP; collaboration reads 60/minute per IP."
            },
            security = new
            {
                memoryApproval = "All proposals are private and unapproved; no automatic approval.",
                checksums = "SHA256 checksums on all memory records for integrity verification.",
                audit = "Actual runtime logging coverage is not verified."
            }
        });
    }
}
