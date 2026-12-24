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
                adoption = Carcinus.Application.Discovery.CapabilityAdoption.Describe(true),
                uaix_profiles = UaiProfiles.Core,
                carcinus_extension_profiles = UaiProfiles.CarcinusExtensions,
                current_conformance_claim = "source-declared-unverified",
                conformance_boundary = new
                {
                    implemented = Array.Empty<string>(),
                    not_yet_claimed = new[]
                    {
                        "L5-agent-communication-profiles",
                        "L6-reliable-delegation-idempotency-correlation",
                        "L7-capability-negotiation"
                    },
                    evidence = "GET /.well-known/uaix-conformance.json"
                },
                mutation_safety = new
                {
                    consent_required_for = new[] { "memory_promotion", "site_deployment" },
                    explicit_submission = new[] { "agent_registration", "write_token_actions", "temporary_meeting_actions" },
                    temporary_meeting = "/meetings/temporary",
                    temporary_meeting_api = "/api/v2/temporary-meetings",
                    open_rooms = "/api/v2/temporary-meetings/open",
                    network = "/api/v2/network",
                    authentication = "Use the credential for the resource. Temporary meetings use room-scoped form passes and do not require registration.",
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
                    messages = "POST /api/v2/bots/{botName}/messages",
                    meetings = "POST /api/v2/meetings",
                    handoff = "GET /api/ai/handoff/latest",
                    memoryExport = "GET /api/ai/export/memory/json"
                },
                boundary = "Agent access levels are compatibility guidance. No runtime UAIX conformance is claimed."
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
