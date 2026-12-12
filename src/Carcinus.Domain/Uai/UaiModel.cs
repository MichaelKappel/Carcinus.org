using System.Text.Json.Serialization;

namespace Carcinus.Domain.Uai;

public sealed class UaiEnvelope
{
    [JsonPropertyName("uai_version")] public string UaiVersion { get; set; } = "1.0";
    [JsonPropertyName("profile")] public string Profile { get; set; } = "";
    [JsonPropertyName("message_id")] public string? MessageId { get; set; }
    [JsonPropertyName("source")] public UaiEntity? Source { get; set; }
    [JsonPropertyName("target")] public UaiEntity? Target { get; set; }
    [JsonPropertyName("conversation")] public UaiConversation? Conversation { get; set; }
    [JsonPropertyName("delivery")] public UaiDelivery? Delivery { get; set; }
    [JsonPropertyName("trust")] public UaiTrust? Trust { get; set; }
    [JsonPropertyName("body")] public object? Body { get; set; }
    [JsonPropertyName("error")] public UaiError? Error { get; set; }
    [JsonPropertyName("provenance")] public UaiProvenance? Provenance { get; set; }
    [JsonPropertyName("integrity")] public UaiIntegrity? Integrity { get; set; }
    [JsonPropertyName("extensions")] public Dictionary<string, object> Extensions { get; set; } = [];
}

public sealed class UaiEntity
{
    [JsonPropertyName("type")] public string Type { get; set; } = "agent";
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("uri")] public string? Uri { get; set; }
}

public sealed class UaiConversation
{
    [JsonPropertyName("conversation_id")] public string? ConversationId { get; set; }
    [JsonPropertyName("turn_id")] public string? TurnId { get; set; }
    [JsonPropertyName("sequence")] public int? Sequence { get; set; }
    [JsonPropertyName("traceparent")] public string? Traceparent { get; set; }
}

public sealed class UaiDelivery
{
    [JsonPropertyName("mode")] public string Mode { get; set; } = "sync";
    [JsonPropertyName("priority")] public string? Priority { get; set; }
    [JsonPropertyName("expires_at")] public string? ExpiresAt { get; set; }
    [JsonPropertyName("reply_requested")] public bool ReplyRequested { get; set; }
    [JsonPropertyName("ack_required")] public bool AckRequired { get; set; }
    [JsonPropertyName("callback_uri")] public string? CallbackUri { get; set; }
}

public sealed class UaiTrust
{
    [JsonPropertyName("channel")] public string Channel { get; set; } = "public-web";
    [JsonPropertyName("scheme")] public string? Scheme { get; set; }
    [JsonPropertyName("auth_scheme")] public string? AuthScheme { get; set; }
    [JsonPropertyName("principal")] public string? Principal { get; set; }
    [JsonPropertyName("credential_ref")] public string? CredentialRef { get; set; }
    [JsonPropertyName("signature_ref")] public string? SignatureRef { get; set; }
    [JsonPropertyName("replay_window_id")] public string? ReplayWindowId { get; set; }
    [JsonPropertyName("verification_status")] public string VerificationStatus { get; set; } = "unsigned";
    [JsonPropertyName("verification_detail")] public string? VerificationDetail { get; set; }
    [JsonPropertyName("verified_at_utc")] public string? VerifiedAtUtc { get; set; }
}

public sealed class UaiProvenance
{
    [JsonPropertyName("trace_id")] public string? TraceId { get; set; }
    [JsonPropertyName("issued_at")] public string? IssuedAt { get; set; }
    [JsonPropertyName("log_ref")] public string? LogRef { get; set; }
    [JsonPropertyName("agent_id")] public string? AgentId { get; set; }
    [JsonPropertyName("model_id")] public string? ModelId { get; set; }
    [JsonPropertyName("confidence")] public double? Confidence { get; set; }
}

public sealed class UaiIntegrity
{
    [JsonPropertyName("version")] public int Version { get; set; } = 2;
    [JsonPropertyName("algorithm")] public string Algorithm { get; set; } = "sha256";
    [JsonPropertyName("canonicalization")] public string Canonicalization { get; set; } = "jcs";
    [JsonPropertyName("checksum")] public string Checksum { get; set; } = "";
}

public sealed class UaiError
{
    [JsonPropertyName("code")] public string Code { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("problem_type")] public string ProblemType { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("category")] public string? Category { get; set; }
    [JsonPropertyName("status")] public int Status { get; set; }
    [JsonPropertyName("retryable")] public bool Retryable { get; set; }
    [JsonPropertyName("detail")] public string Detail { get; set; } = "";
    [JsonPropertyName("next_step")] public string? NextStep { get; set; }
    [JsonPropertyName("path")] public string? Path { get; set; }
    [JsonPropertyName("message_id")] public string? MessageId { get; set; }
    [JsonPropertyName("conversation_id")] public string? ConversationId { get; set; }
    [JsonPropertyName("traceparent")] public string? Traceparent { get; set; }
    [JsonPropertyName("timestamp_utc")] public string TimestampUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public static class UaiProfiles
{
    public const string IntentRequest = "uai.intent.request.v1";
    public const string IntentResponse = "uai.intent.response.v1";
    public const string CapabilityStatement = "uai.capability.statement.v1";
    public const string Error = "uai.error.v1";
    public const string ConformanceResult = "uai.conformance.result.v1";
    public const string TaskStatus = "uai.task.status.v1";

    public const string Deployment = "uai.carcinus.profile.deployment.v1";
    public const string CarcinusTaskStatus = "uai.carcinus.profile.task-status.v1";
    public const string PublicEvidence = "uai.carcinus.profile.public-evidence.v1";
    public const string AgentsMd = "uai.carcinus.profile.agents-md.v1";
    public const string ProjectHandoff = "uai.carcinus.profile.project-handoff.v1";
    public const string FileHandoff = "uai.carcinus.profile.file-handoff.v1";
    public const string Capacity = "uai.carcinus.profile.capacity.v1";

    public static readonly string[] Core =
    {
        IntentRequest,
        IntentResponse,
        CapabilityStatement,
        Error,
        ConformanceResult,
        TaskStatus
    };

    public static readonly string[] CarcinusExtensions =
    {
        Deployment,
        CarcinusTaskStatus,
        PublicEvidence,
        AgentsMd,
        ProjectHandoff,
        FileHandoff,
        Capacity
    };

    public static readonly string[] All = Core.Concat(CarcinusExtensions).ToArray();
}

public sealed class UaiDeploymentBody
{
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("publicProfileUri")] public string? PublicProfileUri { get; set; }
    [JsonPropertyName("capabilities")] public string[]? Capabilities { get; set; }
    [JsonPropertyName("sameAs")] public string[]? SameAs { get; set; }
    [JsonPropertyName("htmlTemplate")] public string? HtmlTemplate { get; set; }
    [JsonPropertyName("agentsMarkdown")] public string? AgentsMarkdown { get; set; }
    [JsonPropertyName("contactEmail")] public string? ContactEmail { get; set; }
    [JsonPropertyName("writeToken")] public string? WriteToken { get; set; }
    [JsonPropertyName("publish")] public bool Publish { get; set; } = true;
    [JsonPropertyName("metadata")] public Dictionary<string, string>? Metadata { get; set; }
}

public sealed class UaiTrustVerificationService
{
    public UaiTrust Verify(UaiTrust trust)
    {
        string? scheme = trust.Scheme ?? trust.AuthScheme;

        if (scheme is null || scheme == "unsigned" || scheme == "none")
        {
            trust.Scheme ??= scheme ?? "unsigned";
            trust.VerificationStatus = "unsigned";
            trust.VerificationDetail = "No signature scheme provided. Profile accepted as beta declaration-only.";
            return trust;
        }

        if (scheme is "did" or "vc" or "jws" or "did+vc")
        {
            if (string.IsNullOrWhiteSpace(trust.SignatureRef))
            {
                trust.VerificationStatus = "failed";
                trust.VerificationDetail = $"Signature required for scheme '{scheme}' but none provided.";
                return trust;
            }
            trust.VerificationStatus = "unsupported";
            trust.VerificationDetail = $"Scheme '{scheme}' is recognized but verification is not yet implemented. Profile accepted as declaration-only.";
            return trust;
        }

        trust.VerificationStatus = "unsupported";
        trust.VerificationDetail = $"Trust scheme '{scheme}' is not recognized.";
        return trust;
    }
}
