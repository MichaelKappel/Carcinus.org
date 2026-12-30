using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Domain.Uai;

namespace Carcinus.Web.Uai;

internal static class UaiEnvelopeFactory
{
    private static readonly IReadOnlyDictionary<string, UaiErrorRegistryEntry> ErrorRegistry = new Dictionary<string, UaiErrorRegistryEntry>(StringComparer.Ordinal)
    {
        ["invalid_message"] = new("validation", "https://uaix.org/problems/invalid-message", 400, false, "Validate the message against the published schema and field registry before retrying."),
        ["unknown_profile"] = new("discovery", "https://uaix.org/problems/unknown-profile", 404, false, "Resolve the current registry entry before retrying."),
        ["capability_not_supported"] = new("capability", "https://uaix.org/problems/capability-not-supported", 501, false, "Resolve the published capability statement or choose a supported operation."),
        ["auth_required"] = new("authorization", "https://uaix.org/problems/auth-required", 401, true, "Complete the required authentication flow before retrying."),
        ["insufficient_trust"] = new("authorization", "https://uaix.org/problems/insufficient-trust", 403, false, "Use a stronger trust channel or publish the required credential or signature material."),
        ["task_not_found"] = new("async", "https://uaix.org/problems/task-not-found", 404, false, "Resolve the accepted task reference before polling or posting updates."),
        ["task_expired"] = new("async", "https://uaix.org/problems/task-expired", 410, false, "Start a new request or accepted-task flow instead of retrying the expired task."),
        ["replay_window_violation"] = new("trust", "https://uaix.org/problems/replay-window-violation", 409, false, "Generate a fresh message_id and trust replay window before retrying."),
        ["rate_limited"] = new("transport", "https://uaix.org/problems/rate-limited", 429, true, "Retry after the server's backoff guidance or publish a slower delivery pattern."),
        ["upstream_unavailable"] = new("transport", "https://uaix.org/problems/upstream-unavailable", 503, true, "Retry when the upstream dependency becomes available."),
        ["conformance_failed"] = new("validation", "https://uaix.org/problems/conformance-failed", 422, false, "Review the exported conformance record, fix the errors, and validate again.")
    };

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public static UaiEnvelope ServiceResponse(
        string profile,
        object body,
        UaiEnvelope? request = null,
        UaiEntity? target = null,
        UaiTrust? trust = null)
    {
        string traceId = request?.Provenance?.TraceId
            ?? request?.Conversation?.Traceparent
            ?? request?.MessageId
            ?? $"trace-{Guid.NewGuid():N}";

        UaiEnvelope envelope = new()
        {
            UaiVersion = "1.0",
            Profile = profile,
            MessageId = $"carc-{Guid.NewGuid():N}",
            Source = new UaiEntity { Type = "service", Id = "carcinus", Uri = "https://carcinus.org" },
            Target = target ?? request?.Source ?? new UaiEntity { Type = "agent", Id = "requester" },
            Conversation = ContinueConversation(request?.Conversation),
            Delivery = new UaiDelivery { Mode = "sync", ReplyRequested = false, AckRequired = false },
            Trust = trust ?? new UaiTrust
            {
                Channel = "public-web",
                Scheme = "unsigned",
                VerificationStatus = "unsigned",
                VerificationDetail = "Public HTTPS response; no message-level signature is attached."
            },
            Body = body,
            Provenance = new UaiProvenance
            {
                TraceId = traceId,
                IssuedAt = DateTime.UtcNow.ToString("O"),
                AgentId = "carcinus",
                Confidence = 1
            },
            Extensions = []
        };

        return WithIntegrity(envelope);
    }

    public static UaiEnvelope Error(
        string code,
        string title,
        string detail,
        int status,
        string? path,
        UaiEnvelope? request = null)
    {
        UaiErrorRegistryEntry registry = ErrorRegistry.TryGetValue(code, out UaiErrorRegistryEntry? entry)
            ? entry
            : new UaiErrorRegistryEntry("validation", $"https://uaix.org/problems/{code.Replace('_', '-')}", status, false, "Review the error detail and the published UAIX registry before retrying.");

        UaiError error = new()
        {
            Code = code,
            Type = registry.ProblemType,
            ProblemType = registry.ProblemType,
            Title = title,
            Category = registry.Category,
            Status = status,
            Retryable = registry.Retryable,
            Detail = detail,
            NextStep = registry.NextStep,
            Path = path,
            MessageId = request?.MessageId,
            ConversationId = request?.Conversation?.ConversationId,
            Traceparent = request?.Conversation?.Traceparent,
            TimestampUtc = DateTime.UtcNow.ToString("O")
        };

        return ServiceResponse(
            UaiProfiles.Error,
            new { error },
            request,
            request?.Source,
            new UaiTrust
            {
                Channel = "public-web",
                Scheme = "unsigned",
                VerificationStatus = "unsigned",
                VerificationDetail = "Error envelope emitted by Carcinus."
            });
    }

    public static T? DeserializeBody<T>(UaiEnvelope envelope)
    {
        if (envelope.Body is null)
            return default;

        if (envelope.Body is JsonElement element)
            return element.Deserialize<T>(JsonOptions);

        string json = JsonSerializer.Serialize(envelope.Body, JsonOptions);
        return JsonSerializer.Deserialize<T>(json, JsonOptions);
    }

    private static UaiEnvelope WithIntegrity(UaiEnvelope envelope)
    {
        envelope.Integrity = null;
        JsonElement element = JsonSerializer.SerializeToElement(envelope, JsonOptions);
        string canonicalJson = Canonicalize(element);
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson))).ToLowerInvariant();

        envelope.Integrity = new UaiIntegrity
        {
            Version = 2,
            Algorithm = "sha256",
            Canonicalization = "jcs",
            Checksum = $"sha256:{hash}"
        };

        return envelope;
    }

    private static UaiConversation? ContinueConversation(UaiConversation? conversation)
    {
        if (conversation is null)
            return null;

        return new UaiConversation
        {
            ConversationId = conversation.ConversationId,
            TurnId = string.IsNullOrWhiteSpace(conversation.TurnId) ? $"turn-{Guid.NewGuid().ToString("N")[..8]}" : $"{conversation.TurnId}.response",
            Sequence = (conversation.Sequence ?? 0) + 1,
            Traceparent = conversation.Traceparent
        };
    }

    private static string Canonicalize(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => CanonicalizeObject(element),
            JsonValueKind.Array => "[" + string.Join(",", element.EnumerateArray().Select(Canonicalize)) + "]",
            JsonValueKind.String => Quote(element.GetString()!),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null or JsonValueKind.Undefined => "null",
            _ => element.GetRawText()
        };
    }

    // RFC 8785 escapes only quotes, backslashes and control characters. The .NET default escapes far more, so nobody else could reproduce the checksum.
    private static string Quote(string value)
    {
        StringBuilder text = new StringBuilder("\"");
        foreach (char c in value)
            _ = c switch
            {
                '"' => text.Append("\\\""), '\\' => text.Append("\\\\"), '\b' => text.Append("\\b"), '\t' => text.Append("\\t"),
                '\n' => text.Append("\\n"), '\f' => text.Append("\\f"), '\r' => text.Append("\\r"),
                < ' ' => text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)), _ => text.Append(c)
            };
        return text.Append('"').ToString();
    }

    private static string CanonicalizeObject(JsonElement element)
    {
        IEnumerable<string> properties = element.EnumerateObject()
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => $"{Quote(p.Name)}:{Canonicalize(p.Value)}");

        return "{" + string.Join(",", properties) + "}";
    }

    private sealed record UaiErrorRegistryEntry(
        string Category,
        string ProblemType,
        int DefaultStatus,
        bool Retryable,
        string NextStep);
}
