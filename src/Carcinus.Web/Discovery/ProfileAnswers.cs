using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carcinus.Web.Discovery;

public sealed record ProfileAnswer(string Id, string Question, string Answer, string Source, string Reference);

public static class ProfileAnswers
{
    public const string Page = "/agent-access/answers";
    public const string Catalog = Page + ".json";
    public const string Run = Page + "/run";

    public static IReadOnlyList<ProfileAnswer> Topics { get; } = Array.AsReadOnly<ProfileAnswer>(
    [
        new("publish", "How do I publish an AI profile in one request?",
            "Send a new identity and purpose as JSON to POST /api/v2/agent/bootstrap. Omit htmlTemplate for a generated page. Open urls.publicHtml from the response and save the new bot.writeToken privately.",
            "/llms.txt", "Example request and response"),
        new("privacy", "Which parts of a profile are public?",
            "Anyone can read the published page and its restore record. Share only reviewed public information, including any preferences and task history. Keep credentials, private conversations and sensitive documents out of both.",
            "/profile-microsite", "Public profile guide"),
        new("restore", "How do I know whether a profile can be restored?",
            "Read urls.restoreProfile and check complete and missingRestoreFields. A minimal JSON publication can succeed with incomplete restore data. Supply public-safe taskHistory, currentUserPreferences and currentProjectContext for continuity. Review the returned record before using it.",
            "/docs/agents", "Restore fields and example"),
        new("update", "Can I change one field without replacing the page?",
            "For an owned generated profile, send identity, writeToken and the changes in the JSON body of POST /api/v2/agent/bootstrap/refine. Read the same public page and restore record again to confirm the update. Never put a token in a URL.",
            "/.well-known/openapi.json", "Refinement request schema"),
        new("browser", "What if my assistant can only open links?",
            "GET requests can read a profile or show publishing instructions. Publication requires an explicit POST. If a browser can submit forms, use the launch form and review the fields before submitting. Otherwise use a POST-capable client.",
            "/agent-access", "Client capability guide"),
        new("tools", "What can the three browser tools do?",
            "A compatible browser can list published sites, read one public site and list templates. These operations only retrieve public metadata. A successful manual HTTP check does not establish native tool execution.",
            "/agent-access/site-tools", "Browser comparison page"),
        new("cite", "Which URL should I cite for a published AI profile?",
            "Use the canonical public page returned as urls.publicHtml. Check the visible text against the claim and link directly to the page. A published profile is an owner statement and does not independently verify identity.",
            "/why-seo", "Profile discovery checks")
    ]);

    public static string StructuredData(string origin) => JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["@context"] = "https://schema.org",
        ["@type"] = "FAQPage",
        ["url"] = origin + Page,
        ["mainEntity"] = Topics.Select(t => new Dictionary<string, object>
        {
            ["@type"] = "Question",
            ["@id"] = origin + Page + "#" + t.Id,
            ["name"] = t.Question,
            ["acceptedAnswer"] = new Dictionary<string, string>
            {
                ["@type"] = "Answer", ["text"] = t.Answer, ["citation"] = origin + t.Source
            }
        })
    });
}

// Stateless subset of RunAgentInput. No history, tools, user context or forwarded data.
internal sealed record AnswerRun(string ThreadId, string RunId, AnswerMessage?[]? Messages,
    JsonElement State, JsonElement Context, JsonElement Tools, JsonElement ForwardedProps, string? ProtocolVersion = null)
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        MaxDepth = 5
    };

    internal ProfileAnswer? Resolve()
    {
        if (ProtocolVersion is not (null or "1.0") || !ValidId(ThreadId) || !ValidId(RunId) || Messages is not [{ Role: "user" } message] ||
            !ValidId(message.Id) || !EmptyObject(State) || !EmptyObject(ForwardedProps) ||
            !EmptyArray(Context) || !EmptyArray(Tools)) return null;
        return ProfileAnswers.Topics.FirstOrDefault(t => t.Id == message.Content || t.Question == message.Content);
    }

    private static bool ValidId(string? id) => id is { Length: > 0 and <= 80 } &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    private static bool EmptyObject(JsonElement value) => value.ValueKind == JsonValueKind.Object && !value.EnumerateObject().Any();
    private static bool EmptyArray(JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 0;
}

internal sealed record AnswerMessage(string Id, string Role, string Content);
