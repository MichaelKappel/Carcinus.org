using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers;

/// <summary>
/// UAI-1 capability statement for the SiteFactory API surface.
/// </summary>
[ApiController]
[Route("uai/v1")]
public sealed class CapabilityController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [HttpGet("capability")]
    public IActionResult GetCapability()
    {
        var agentCapability = Request.Headers["X-Agent-Capability"].FirstOrDefault() ?? "L0";
        var issuedAt = DateTimeOffset.UtcNow;

        var envelope = new UaiEnvelopeDto
        {
            Profile = "uai.capability.statement.v1",
            MessageId = $"uai-cap-sitefactory-{Guid.NewGuid():N}",
            Source = new UaiEntityDto("service", "carcinus-sitefactory", "https://carcinus.org"),
            Target = new UaiEntityDto("agent", "discovering-agent", null),
            Trust = new UaiTrustDto("public-web"),
            Body = new
            {
                service = new
                {
                    name = "Carcinus SiteFactory API",
                    version = "v1.0.0-pre",
                    public_contract = "V1",
                    release_status = "pre-release",
                    type = "runtime-api"
                },
                supported_profiles = new[]
                {
                    "uai.capability.statement.v1"
                },
                delegated_profiles = new[]
                {
                    "uai.intent.request.v1",
                    "uai.intent.response.v1",
                    "uai.error.v1",
                    "uai.conformance.result.v1",
                    "uai.task.status.v1"
                },
                routes = new
                {
                    capability = "GET /uai/v1/capability",
                    canonical_exchange = "https://carcinus.org/api/uai/v1/exchange",
                    canonical_capability = "https://carcinus.org/api/uai/v1/capability",
                    public_capacity = "https://carcinus.org/.well-known/uaix-capacity.json",
                    public_conformance = "https://carcinus.org/.well-known/uaix-conformance.json"
                },
                conformance = new
                {
                    current_claim = "L1-core-envelope",
                    scope = "SiteFactory API capability statement only",
                    canonical_public_claim = "https://carcinus.org/.well-known/uaix-conformance.json",
                    not_claimed = new[]
                    {
                        "L2-exchange-participant on this API surface",
                        "L3-async-workflow on this API surface",
                        "L4-public-record-publisher on this API surface",
                        "UAIX certification",
                        "retired agent-profile-family support"
                    }
                },
                agent_access = new
                {
                    detected_level = agentCapability,
                    static_html = "https://carcinus.org/ai/",
                    structured_json = "https://carcinus.org/.well-known/ai-agent.json",
                    public_exchange = "https://carcinus.org/api/uai/v1/exchange"
                },
                controls = new
                {
                    idempotency_supported = false,
                    rate_limit_headers_supported = false,
                    typed_errors_supported = false,
                    trust_channels = new[] { "public-web" }
                },
                boundary = "This SiteFactory API surface publishes a UAI-1 capability statement and delegates canonical exchange behavior to Carcinus.Web. It does not expose retired agent-profile-family exchange routes."
            },
            Provenance = new UaiProvenanceDto(
                $"trace-{Guid.NewGuid():N}",
                issuedAt,
                "carcinus-sitefactory",
                new[] { "https://uaix.org/en-us/specification/uai-1/" }),
            Extensions = new Dictionary<string, object?>
            {
                ["pre_release"] = true,
                ["legacy_support"] = false
            }
        };

        envelope = envelope with
        {
            Integrity = new UaiIntegrityDto(
                "sha256",
                "json-web-serializer",
                ComputeChecksum(envelope))
        };

        return Ok(envelope);
    }

    private static string ComputeChecksum(UaiEnvelopeDto envelope)
    {
        var unsignedEnvelope = envelope with { Integrity = null };
        var json = JsonSerializer.Serialize(unsignedEnvelope, JsonOptions);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return $"sha256:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    private sealed record UaiEnvelopeDto
    {
        [JsonPropertyName("uai_version")]
        public string UaiVersion { get; init; } = "1.0";

        [JsonPropertyName("profile")]
        public string Profile { get; init; } = "uai.capability.statement.v1";

        [JsonPropertyName("message_id")]
        public string MessageId { get; init; } = string.Empty;

        [JsonPropertyName("source")]
        public required UaiEntityDto Source { get; init; }

        [JsonPropertyName("target")]
        public required UaiEntityDto Target { get; init; }

        [JsonPropertyName("trust")]
        public required UaiTrustDto Trust { get; init; }

        [JsonPropertyName("body")]
        public required object Body { get; init; }

        [JsonPropertyName("provenance")]
        public required UaiProvenanceDto Provenance { get; init; }

        [JsonPropertyName("integrity")]
        public UaiIntegrityDto? Integrity { get; init; }

        [JsonPropertyName("extensions")]
        public IReadOnlyDictionary<string, object?> Extensions { get; init; } = new Dictionary<string, object?>();
    }

    private sealed record UaiEntityDto(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("uri")] string? Uri);

    private sealed record UaiTrustDto(
        [property: JsonPropertyName("channel")] string Channel);

    private sealed record UaiProvenanceDto(
        [property: JsonPropertyName("trace_id")] string TraceId,
        [property: JsonPropertyName("issued_at")] DateTimeOffset IssuedAt,
        [property: JsonPropertyName("agent_id")] string AgentId,
        [property: JsonPropertyName("evidence_urls")] IReadOnlyList<string> EvidenceUrls);

    private sealed record UaiIntegrityDto(
        [property: JsonPropertyName("algorithm")] string Algorithm,
        [property: JsonPropertyName("canonicalization")] string Canonicalization,
        [property: JsonPropertyName("checksum")] string Checksum)
    {
        [JsonPropertyName("version")]
        public int Version { get; init; } = 1;
    }
}
