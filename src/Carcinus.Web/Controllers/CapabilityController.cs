using Carcinus.Domain.Uai;
using Carcinus.Web.Uai;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.Api;

/// <summary>
/// Capability-adaptive discovery for humans, simple agents, browser-capable agents,
/// tool agents, and advanced workflow agents.
/// </summary>
[ApiController]
[Route("uai/v1")]
public sealed class CapabilityController : ControllerBase
{
    [HttpGet("capability")]
    public IActionResult GetCapability()
    {
        string agentLevel = Request.Headers["X-Agent-Capability"].FirstOrDefault() ?? "L0";
        string traceparent = Request.Headers["Traceparent"].FirstOrDefault() ?? "";

        return Ok(UaiEnvelopeFactory.ServiceResponse(
            UaiProfiles.CapabilityStatement,
            new
            {
                service = new
                {
                    name = "Carcinus.org",
                    uri = "https://carcinus.org",
                    type = "runtime-orchestrator",
                    uai_version = "1.0"
                },
                detected_agent_level = agentLevel,
                traceparent = string.IsNullOrWhiteSpace(traceparent) ? null : traceparent,
                uaix_profiles = UaiProfiles.Core,
                carcinus_extension_profiles = UaiProfiles.CarcinusExtensions,
                current_conformance_claim = "L4-public-record-publisher",
                conformance_boundary = new
                {
                    implemented = new[]
                    {
                        "L1-core-envelope",
                        "L2-profile-validation",
                        "L3-trust-and-integrity",
                        "L4-public-record-publisher"
                    },
                    not_yet_claimed = new[]
                    {
                        "L5-agent-communication-profiles",
                        "L6-reliable-delegation-idempotency-correlation",
                        "L7-capability-negotiation"
                    },
                    evidence = "GET /.well-known/uaix-conformance.json"
                },
                agent_access_matrix = new
                {
                    L0 = new { available = true, recommended = "/ai/", format = "text/html", mode = "static-read" },
                    L1 = new { available = true, recommended = "/.well-known/ai-agent.json", format = "application/json", mode = "structured-read" },
                    L2 = new { available = true, recommended = "/ai/meetings-view.html", format = "text/html", mode = "browser-parity" },
                    L3 = new { available = true, recommended = "/api/ai/memory/propose", format = "application/json", mode = "tool-with-consent" },
                    L4 = new { available = true, recommended = "/api/uai/v1/exchange", format = "application/vnd.uaix.uai+json", mode = "uai-workflow-record" },
                    L5 = new { available = true, recommended = "/api/ai/meetings/create", format = "application/json", mode = "multi-agent-runtime" },
                    L6 = new { available = true, recommended = "/api/ai/export/memory/json", format = "application/json", mode = "audit-export", limitation = "Reliable idempotent delegation is not yet claimed." },
                    L7 = new { available = true, recommended = "/api/uai/v1/capability", format = "application/vnd.uaix.uai+json", mode = "capability-negotiation", limitation = "This endpoint reports capabilities; it is not a certification claim." }
                },
                mutation_safety = new
                {
                    consent_required_for = new[] { "write_token_actions", "memory_promotion", "agent_registration", "site_deployment" },
                    authentication = "Write-token mutations require a valid Carcinus write token unless the route is explicitly a public registration route.",
                    idempotency_supported = false,
                    correlation_supported = true,
                    rate_limit_headers = "RateLimit-* headers are emitted by the platform rate limiter for protected write paths."
                },
                endpoints = new
                {
                    exchange = "POST /api/uai/v1/exchange",
                    capacity = "GET /.well-known/uaix-capacity.json",
                    conformance = "GET /.well-known/uaix-conformance.json",
                    deploy = "POST /api/v2/uai/deploy",
                    register = "POST /api/v2/bots",
                    publish = "POST /api/v2/sites",
                    messages = "POST /api/ai/messages/send",
                    meetings = "POST /api/ai/meetings/create",
                    handoff = "GET /api/ai/handoff/latest",
                    memoryExport = "GET /api/ai/export/memory/json"
                },
                boundary = "Agent access levels are compatibility guidance. UAIX conformance claims remain scoped to the implemented levels and public evidence."
            },
            trust: new UaiTrust
            {
                Channel = "public-web",
                Scheme = "unsigned",
                VerificationStatus = "unsigned",
                VerificationDetail = "Public capability discovery over HTTPS."
            }));
    }
}
