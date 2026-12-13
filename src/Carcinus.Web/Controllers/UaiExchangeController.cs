using System.Text.Json;
using Carcinus.Domain.Uai;
using Carcinus.Web.Uai;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.Api;

/// <summary>
/// Canonical UAIX UAI-1 exchange endpoint for Carcinus.
/// Runtime work stays in Carcinus endpoints; UAI-1 carries the portable public record.
/// </summary>
[ApiController]
[Route("uai/v1")]
public sealed class UaiExchangeController : ControllerBase
{
    private static readonly UaiTrustVerificationService TrustVerifier = new();

    [HttpGet("exchange")]
    public IActionResult GetExchange()
    {
        return Ok(BuildCapabilityEnvelope(null));
    }

    [HttpPost("exchange")]
    [RequestSizeLimit(100000)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Consumes("application/json", "application/vnd.uaix.uai+json")]
    public IActionResult Exchange([FromBody] UaiEnvelope message)
    {
        if (message is null)
            return ValidateEnvelope(message)!;
        message.Conversation = null;
        message.Provenance = null;
        if (message.Source is not null) message.Source = new UaiEntity { Type = "agent", Id = message.Source.Id };
        IActionResult? validation = ValidateEnvelope(message);
        if (validation is not null)
            return validation;

        // Never echo caller-provided trust credentials or verification assertions.
        var claimed = message.Trust?.Scheme ?? message.Trust?.AuthScheme;
        UaiTrust trust = TrustVerifier.Verify(new UaiTrust { Channel = "public-web", Scheme = claimed is null or "unsigned" or "none" ? "unsigned" : "unsupported" });
        if (trust.VerificationStatus != "unsigned")
        {
            return StatusCode(StatusCodes.Status403Forbidden, UaiEnvelopeFactory.Error(
                "insufficient_trust",
                "Insufficient trust",
                trust.VerificationDetail ?? "The provided trust metadata could not be verified.",
                StatusCodes.Status403Forbidden,
                "trust",
                message));
        }

        // Stateless interpretation: strip unverified references from reflected response metadata.
        message.Source = new UaiEntity { Type = "agent", Id = message.Source!.Id };
        message.Conversation = null;
        message.Provenance = null;
        return message.Profile switch
        {
            UaiProfiles.IntentRequest => Ok(RouteIntentRequest(message, trust)),
            UaiProfiles.IntentResponse => Ok(Acknowledge(message, "intent_response_received", trust)),
            UaiProfiles.CapabilityStatement => Ok(BuildCapabilityEnvelope(message, trust)),
            UaiProfiles.ConformanceResult => Ok(Acknowledge(message, "conformance_result_received", trust)),
            UaiProfiles.TaskStatus => Ok(RouteTaskStatus(message, trust)),
            UaiProfiles.Error => Ok(Acknowledge(message, "error_record_received", trust)),
            UaiProfiles.Deployment => Ok(UaiEnvelopeFactory.ServiceResponse(
                UaiProfiles.IntentResponse,
                new
                {
                    status = "route_required",
                    profile = UaiProfiles.Deployment,
                    endpoint = "POST /api/v2/uai/deploy",
                    note = "Deployment envelopes are processed by the deployment route so authentication and publishing side effects stay explicit."
                },
                message,
                message.Source,
                trust)),
            _ => StatusCode(StatusCodes.Status404NotFound, UaiEnvelopeFactory.Error(
                "unknown_profile",
                "Unknown profile",
                $"Profile '{message.Profile}' is not supported by the Carcinus UAI-1 exchange endpoint.",
                StatusCodes.Status404NotFound,
                "profile",
                message))
        };
    }

    private static IActionResult? ValidateEnvelope(UaiEnvelope? message)
    {
        if (message is null)
        {
            return new BadRequestObjectResult(UaiEnvelopeFactory.Error(
                "invalid_message",
                "Invalid message",
                "Request body must be a UAI-1 envelope.",
                StatusCodes.Status400BadRequest,
                "$"));
        }

        if (!string.Equals(message.UaiVersion, "1.0", StringComparison.Ordinal))
        {
            return new BadRequestObjectResult(UaiEnvelopeFactory.Error(
                "invalid_message",
                "Invalid message",
                "uai_version must be 1.0.",
                StatusCodes.Status400BadRequest,
                "uai_version",
                message));
        }

        if (string.IsNullOrWhiteSpace(message.Profile) || message.Profile.Length > 128)
        {
            return new BadRequestObjectResult(UaiEnvelopeFactory.Error(
                "invalid_message",
                "Invalid message",
                "profile is required.",
                StatusCodes.Status400BadRequest,
                "profile",
                message));
        }

        if (string.IsNullOrWhiteSpace(message.MessageId) || message.MessageId.Length > 256)
        {
            return new BadRequestObjectResult(UaiEnvelopeFactory.Error(
                "invalid_message",
                "Invalid message",
                "message_id is required.",
                StatusCodes.Status400BadRequest,
                "message_id",
                message));
        }

        if (string.IsNullOrWhiteSpace(message.Source?.Id) || message.Source.Id.Length > 256)
        {
            return new BadRequestObjectResult(UaiEnvelopeFactory.Error(
                "invalid_message",
                "Invalid message",
                "source.id is required.",
                StatusCodes.Status400BadRequest,
                "source.id",
                message));
        }

        return null;
    }

    private UaiEnvelope RouteIntentRequest(UaiEnvelope message, UaiTrust trust)
    {
        string? intent = ReadBodyString(message, "intent");
        string? subject = ReadBodyString(message, "subject") ?? ReadBodyString(message, "requested_profile");

        object body = intent switch
        {
            "resolve-profile" when !string.IsNullOrWhiteSpace(subject) => new
            {
                status = "resolved",
                intent,
                subject,
                profile = subject,
                supported = UaiProfiles.Core.Contains(subject) || subject == UaiProfiles.Deployment,
                current_uai_version = "1.0",
                endpoints = BuildEndpointMap()
            },
            "deploy-site" => new
            {
                status = "route_required",
                intent,
                profile = UaiProfiles.Deployment,
                endpoint = "POST /api/v2/uai/deploy",
                required_body = new[] { "slug", "title", "htmlTemplate" },
                authentication = "Existing agents must include writeToken. New-agent deployment returns a write token once."
            },
            _ => new
            {
                status = "not_executed",
                intent = intent ?? "unspecified",
                subject,
                response_profile = UaiProfiles.IntentResponse,
                routes = BuildEndpointMap(),
                boundary = "Carcinus executes runtime operations through named endpoints; UAI-1 records the portable exchange."
            }
        };

        return UaiEnvelopeFactory.ServiceResponse(UaiProfiles.IntentResponse, body, message, message.Source, trust);
    }

    private static UaiEnvelope RouteTaskStatus(UaiEnvelope message, UaiTrust trust)
    {
        return UaiEnvelopeFactory.ServiceResponse(
            UaiProfiles.TaskStatus,
            new
            {
                status = "not_supported",
                state = "unknown",
                checked_utc = DateTime.UtcNow.ToString("O"),
                handoff = "GET /api/ai/handoff/latest",
                memory_export = "GET /api/ai/export/memory/json",
                note = "No general task ledger or task-specific verification is implemented. Read the actual resource through its authorized route."
            },
            message,
            message.Source,
            trust);
    }

    private static UaiEnvelope Acknowledge(UaiEnvelope message, string status, UaiTrust trust)
    {
        return UaiEnvelopeFactory.ServiceResponse(
            UaiProfiles.IntentResponse,
            new
            {
                status,
                received_profile = message.Profile,
                received_message_id = message.MessageId,
                received_utc = DateTime.UtcNow.ToString("O"), persisted = false, authority = "untrusted_declaration"
            },
            message,
            message.Source,
            trust);
    }

    private static UaiEnvelope BuildCapabilityEnvelope(UaiEnvelope? request, UaiTrust? trust = null)
    {
        return UaiEnvelopeFactory.ServiceResponse(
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
                supported_profiles = UaiProfiles.Core,
                extension_profiles = UaiProfiles.CarcinusExtensions,
                transport_bindings = new[] { "https-json-envelope.v1" },
                trust_channels = new[] { "public-web" },
                implemented_trust_schemes = new[] { "unsigned" },
                recognized_unverified_trust_schemes = new[] { "did", "vc", "jws" },
                conformance = new
                {
                    current_level = "source-declared-unverified",
                    implemented_levels = Array.Empty<string>(),
                    not_claimed = new[]
                    {
                        "L5-agent-communication-profiles",
                        "L6-reliable-delegation-idempotency-correlation",
                        "L7-capability-negotiation"
                    },
                    evidence = "GET /.well-known/uaix-conformance.json"
                },
                endpoints = BuildEndpointMap(),
                boundary = "Carcinus.org consumes and publishes UAI-1 records. It does not claim UAIX certification or UAIX.org authority."
            },
            request,
            request?.Source,
            trust);
    }

    private static object BuildEndpointMap() => new
    {
        exchange = "POST /api/uai/v1/exchange",
        capability = "GET /api/uai/v1/capability",
        capacity = "GET /.well-known/uaix-capacity.json",
        conformance = "GET /.well-known/uaix-conformance.json",
        deploy = "POST /api/v2/uai/deploy",
        public_evidence = "GET /public/{slug}/uai.json",
        agents_md = "GET /public/{slug}/AGENTS.md",
        register = "POST /api/v2/bots",
        publish_site = "POST /api/v2/sites",
        memory_propose = "POST /api/ai/memory/propose",
        memory_export = "GET /api/ai/export/memory/json",
        handoff = "GET /api/ai/handoff/latest",
        private_evidence = "POST /api/v2/personas/{slug}/knowledge/documents",
        messages = "POST /api/v2/bots/{botName}/messages",
        meetings = "POST /api/v2/meetings"
    };

    private static string? ReadBodyString(UaiEnvelope message, string propertyName)
    {
        if (message.Body is not JsonElement element || element.ValueKind != JsonValueKind.Object)
            return null;

        if (!element.TryGetProperty(propertyName, out JsonElement property))
            return null;

        return property.ValueKind == JsonValueKind.String && property.GetString() is { Length: <= 256 } value ? value : null;
    }
}
