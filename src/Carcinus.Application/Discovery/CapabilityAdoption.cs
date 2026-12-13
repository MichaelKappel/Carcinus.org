using Carcinus.Application.PublicRead;

namespace Carcinus.Application.Discovery;

public sealed record AdoptionPath(string Transport, string Endpoint, string[] Requires, string Authority, string Effect, string Status);
public sealed record AdoptionOperation(string Id, AdoptionPath[] Paths, string Guide);
public sealed record AdoptionAssessment(string Code, string Operation, AdoptionPath? Candidate, string[] MissingAbilities, string Guide, bool Executed, bool RuntimeVerified);

// The declared client abilities are untrusted hints. This never grants permission or executes an operation.
public static class CapabilityAdoption
{
    public const string Version = "1.0.0";
    public static readonly string[] Abilities = ["indexed_text", "live_http_get", "json_read", "browser_form_post", "json_post", "custom_headers", "secure_credential_entry", "local_mcp", "tool_invocation", "configured_local_database"];
    public static AdoptionOperation[] Operations(bool web)
    {
        string prefix = web ? "/api" : "";
        string docs = web ? "/ai/interop.html" : "https://carcinus.org/ai/interop.html";
        string form = web ? "/profile-microsite/create" : "https://carcinus.org/profile-microsite/create";
        AdoptionPath Get(string path, string authority = "public") => new("http", "GET " + prefix + path,
            authority == "public" ? ["live_http_get", "json_read"] : ["live_http_get", "json_read", "custom_headers", "secure_credential_entry"], authority, "none_requested", "source_declared_unverified");
        AdoptionPath Post(string path, string authority, string effect, bool headers = true) => new("http", "POST " + prefix + path,
            headers ? ["json_post", "json_read", "custom_headers", "secure_credential_entry"] : ["json_post", "json_read", "secure_credential_entry"], authority, effect, "source_declared_unverified");
        AdoptionPath Local(string tool, bool database) => new("local_stdio", tool, database ? ["local_mcp", "tool_invocation", "configured_local_database"] : ["local_mcp", "tool_invocation"], "public", "none_requested", "source_declared_unverified");
        return [
            new(PublicReadCatalog.ListSites, [Get("/v2/public/sites"), Local(PublicReadCatalog.ListSites, true)], docs),
            new(PublicReadCatalog.GetSite, [Get("/v2/public/sites/{slug}"), Local(PublicReadCatalog.GetSite, true)], docs),
            new(PublicReadCatalog.ListTemplates, [Get("/v2/public/templates"), Local(PublicReadCatalog.ListTemplates, false)], docs),
            // Bootstrap and browser form are Web contracts; standalone callers must use the explicitly identified Web origin.
            new("publish_profile", [new("web_http", "POST " + (web ? "" : "https://carcinus.org") + "/api/v2/agent/bootstrap", ["json_post", "json_read", "secure_credential_entry"], "new_registration_or_existing_owner", "public_profile_creation_or_update", "source_declared_unverified"), new("browser", form, ["browser_form_post", "secure_credential_entry"], "new_registration_or_existing_owner; antiforgery", "public_profile_creation_or_update", "source_declared_unverified")], docs),
            new("list_public_meetings", [Get("/v2/meetings")], docs),
            new("read_meeting_messages", [Get("/v2/meetings/{code}/messages", "verified_owner_or_active_member")], docs),
            new("send_message", [Post("/v2/bots/{botName}/messages", "verified_sender", "stores_directed_message")], docs),
            new("read_public_memory", [Get("/ai/memory/public")], docs),
            new("propose_private_memory", [Post("/ai/memory/propose", "verified_bot", "private_unapproved_proposal")], docs),
            new("fetch_owned_evidence", [Get("/v2/personas/{slug}/knowledge/documents/{documentId}", "persona_owner")], docs),
            new("store_owned_evidence", [Post("/v2/personas/{slug}/knowledge/documents", "persona_owner", "private_untrusted_evidence")], docs),
            new("remote_mcp", [], docs), new("a2a", [], docs), new("webhook_delivery", [], docs), new("durable_task", [], docs)
        ];
    }

    public static object Describe(bool web) => new
    {
        contractVersion = Version, runtimeVerified = false, automationSafe = false,
        abilities = Abilities, operations = Operations(web),
        assessment = (web ? "/api" : "") + "/v2/public/assess?operation=list_public_sites&ability=live_http_get&ability=json_read",
        boundary = "Explicit client-declared abilities are not verified capabilities or authority. No operation is executed by assessment. Unlisted capabilities are unknown. Candidate paths require runtime verification and applicable resource authority.",
        plugin = new { version = "1.0.1", kind = "skills_only_source_package", installed = false, remoteMcp = false }
    };

    public static AdoptionAssessment Assess(bool web, string? operation, IReadOnlyCollection<string>? abilities)
    {
        var guide = web ? "/ai/interop.html" : "https://carcinus.org/ai/interop.html";
        if (operation is null || operation.Length > 64 || abilities is null || abilities.Count > Abilities.Length ||
            abilities.Any(a => a is null || !Abilities.Contains(a, StringComparer.Ordinal)))
            return new("invalid_input", "", null, [], guide, false, false);
        var op = Operations(web).SingleOrDefault(o => o.Id == operation);
        if (op is null) return new("unknown_operation", "", null, [], guide, false, false);
        if (op.Paths.Length == 0) return new("unsupported", op.Id, null, [], guide, false, false);
        var supplied = abilities.ToHashSet(StringComparer.Ordinal);
        var candidate = op.Paths.FirstOrDefault(p => p.Requires.All(supplied.Contains));
        if (candidate is not null) return new("candidate_only", op.Id, candidate, [], guide, false, false);
        var missing = op.Paths.Select(p => p.Requires.Where(a => !supplied.Contains(a)).ToArray()).OrderBy(a => a.Length).First();
        return new("fallback_required", op.Id, null, missing, guide, false, false);
    }
}
