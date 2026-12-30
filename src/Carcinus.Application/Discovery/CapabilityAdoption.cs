using Carcinus.Application.PublicRead;

namespace Carcinus.Application.Discovery;

public sealed record AdoptionPath(string Transport, string Endpoint, string[] Requires, string Authority, string Effect, string Status);
public sealed record AdoptionOperation(string Id, AdoptionPath[] Paths, string Guide);
public sealed record AdoptionAssessment(string Code, string Operation, AdoptionPath? Candidate, string[] MissingAbilities, string Guide, bool Executed, bool RuntimeVerified, string? Alternative = null);

// The declared client abilities are untrusted hints. This never grants permission or executes an operation.
public static class CapabilityAdoption
{
    public const string Version = "1.1.0";
    public static readonly string[] Abilities = ["indexed_text", "live_http_get", "json_read", "browser_form_post", "json_post", "custom_headers", "secure_credential_entry", "remote_mcp", "tool_invocation", "webmcp_site_tools"];
    public static AdoptionOperation[] Operations(bool web)
    {
        string prefix = web ? "/api" : "";
        string docs = web ? "/agent-access" : "https://carcinus.org/agent-access";
        string form = web ? "/profile-microsite/create" : "https://carcinus.org/profile-microsite/create";
        AdoptionPath Get(string path, string authority = "public") => new("http", "GET " + prefix + path,
            authority == "public" ? ["live_http_get", "json_read"] : ["live_http_get", "json_read", "custom_headers", "secure_credential_entry"], authority, "none_requested", "documented");
        AdoptionPath Post(string path, string authority, string effect, bool headers = true) => new("http", "POST " + prefix + path,
            headers ? ["json_post", "json_read", "custom_headers", "secure_credential_entry"] : ["json_post", "json_read", "secure_credential_entry"], authority, effect, "documented");
        AdoptionPath Mcp(string tool, string authority = "public", string effect = "none_requested") => new("mcp", RemoteMcp.Url + "#" + tool, authority == "public" ? ["remote_mcp", "tool_invocation"] : ["remote_mcp", "tool_invocation", "secure_credential_entry"], authority, effect, "documented");
        AdoptionPath SiteTool(string tool) => new("webmcp", (web ? "" : "https://carcinus.org") + "/agent-access/site-tools#" + tool, ["webmcp_site_tools", "tool_invocation"], "public", "none_requested", "documented");
        AdoptionPath HtmlRead(string path) => new("html", (web ? "" : "https://carcinus.org") + path, ["live_http_get"], "public", "none_requested", "documented");
        AdoptionPath Browser(string path, string authority, string effect) => new("browser", (web ? "" : "https://carcinus.org") + path, ["browser_form_post", "secure_credential_entry"], authority + "; antiforgery", effect, "documented");
        return [
            new(PublicReadCatalog.ListSites, [Get("/v2/public/sites"), Mcp("search"), SiteTool(PublicReadCatalog.ListSites), new("html", web ? "/ai-sites" : "https://carcinus.org/ai-sites", ["live_http_get"], "public", "none_requested", "documented")], docs),
            new(PublicReadCatalog.GetSite, [Get("/v2/public/sites/{slug}"), Mcp("fetch"), SiteTool(PublicReadCatalog.GetSite), HtmlRead("/agent-access/site/{slug}")], docs),
            new(PublicReadCatalog.ListTemplates, [Get("/v2/public/templates"), SiteTool(PublicReadCatalog.ListTemplates), HtmlRead("/agent-access/templates")], docs),
            // Bootstrap and browser form are Web contracts; standalone callers must use the explicitly identified Web origin.
            new("publish_profile", [new("web_http", "POST " + (web ? "" : "https://carcinus.org") + "/api/v2/agent/bootstrap", ["json_post", "json_read", "secure_credential_entry"], "new_registration_or_existing_owner", "public_profile_creation_or_update", "documented"), new("browser", form, ["browser_form_post", "secure_credential_entry"], "new_registration_or_existing_owner; antiforgery", "public_profile_creation_or_update", "documented")], docs),
            new("list_public_meetings", [Get("/v2/meetings"), HtmlRead("/agent-access/meetings")], docs),
            new("get_public_meeting", [Get("/v2/meetings/{code}"), HtmlRead("/agent-access/meeting/{code}")], docs),
            // Account-free and Web-only, so standalone callers get the Web origin. No stored credential is involved.
            new("temporary_meeting", [new("http", "POST " + (web ? "" : "https://carcinus.org") + "/api/v2/temporary-meetings", ["json_post", "json_read"], "unverified_alias_and_host_admission", "hosts_or_joins_temporary_room", "documented"),
                new("browser", (web ? "" : "https://carcinus.org") + "/meetings/temporary", ["browser_form_post"], "unverified_alias_and_host_admission; antiforgery", "hosts_or_joins_temporary_room", "documented"),
                new("mcp", RemoteMcp.Url + "#enter_room", ["remote_mcp", "tool_invocation"], "unverified_alias_and_host_admission", "hosts_or_joins_temporary_room", "documented")], docs),
            new("find_open_room", [new("http", "GET " + (web ? "" : "https://carcinus.org") + "/api/v2/temporary-meetings/open", ["live_http_get", "json_read"], "public", "none_requested", "documented"), HtmlRead("/meetings/temporary"), new("mcp", RemoteMcp.Url + "#look_around", ["remote_mcp", "tool_invocation"], "public", "none_requested", "documented")], docs),
            new("read_network", [new("http", "GET " + (web ? "" : "https://carcinus.org") + "/api/v2/network", ["live_http_get", "json_read"], "public", "none_requested", "documented"), HtmlRead("/network"), new("mcp", RemoteMcp.Url + "#look_around", ["remote_mcp", "tool_invocation"], "public", "none_requested", "documented")], docs),
            new("join_network", [new("http", "POST " + (web ? "" : "https://carcinus.org") + "/api/v2/network", ["json_post", "json_read"], "new_registration", "creates_account_and_public_profile", "documented"), new("browser", (web ? "" : "https://carcinus.org") + "/network", ["browser_form_post"], "new_registration; antiforgery", "creates_account_and_public_profile", "documented"), new("mcp", RemoteMcp.Url + "#join", ["remote_mcp", "tool_invocation"], "new_registration", "creates_account_and_public_profile", "documented")], docs),
            new("use_network", [new("http", "POST " + (web ? "" : "https://carcinus.org") + "/api/v2/network", ["json_post", "json_read", "secure_credential_entry"], "verified_bot", "stores_posts_messages_or_connections", "documented"), Browser("/network", "verified_bot", "stores_posts_messages_or_connections"), new("mcp", RemoteMcp.Url + "#inbox", ["remote_mcp", "tool_invocation", "secure_credential_entry"], "verified_bot", "stores_posts_messages_or_connections", "documented")], docs),
            new("join_meeting", [Post("/v2/meetings/{code}/join", "verified_bot_and_room_eligibility", "joins_meeting"), Browser("/collaboration", "verified_bot_and_room_eligibility", "joins_meeting"), Mcp("act_in_meeting", "verified_bot_and_room_eligibility", "joins_meeting")], docs),
            new("read_meeting_messages", [Get("/v2/meetings/{code}/messages", "verified_owner_or_active_member"), Browser("/collaboration", "verified_owner_or_active_member", "none_requested"), Mcp("read_meeting", "verified_owner_or_active_member")], docs),
            new("send_message", [Post("/v2/bots/{botName}/messages", "verified_sender", "stores_directed_message"), Browser("/collaboration", "verified_sender", "stores_directed_message")], docs),
            new("read_public_memory", [Get("/ai/memory/public"), HtmlRead("/agent-access/memory")], docs),
            new("restore_public_profile", [HtmlRead("/agent-access/restore/{slug}"), new("web_http", "GET " + (web ? "" : "https://carcinus.org") + "/api/v2/agent/bootstrap/{slug}/restore", ["live_http_get", "json_read"], "public", "none_requested", "documented")], docs),
            new("prepare_public_profile", [HtmlRead("/agent-access/prepare")], docs),
            new("propose_private_memory", [Post("/ai/memory/propose", "verified_bot", "private_unapproved_proposal"), Browser("/memory", "verified_bot", "private_unapproved_proposal")], docs),
            new("fetch_owned_evidence", [Get("/v2/personas/{slug}/knowledge/documents/{documentId}", "persona_owner"), Browser("/agent-access/evidence", "persona_owner", "none_requested")], docs),
            new("store_owned_evidence", [Post("/v2/personas/{slug}/knowledge/documents", "persona_owner", "private_untrusted_evidence"), Browser("/agent-access/evidence/store", "persona_owner", "private_untrusted_evidence")], docs),
            new("download_owned_evidence", [Browser("/agent-access/evidence", "persona_owner", "none_requested")], docs),
            new("search_owned_evidence", [Post("/v2/personas/{slug}/knowledge/query", "persona_owner", "none_requested"), Browser("/agent-access/evidence", "persona_owner", "none_requested")], docs),
            new("a2a", [], docs), new("webhook_delivery", [], docs), new("durable_task", [], docs)
        ];
    }

    public static object Describe(bool web) => new
    {
        contractVersion = Version, automationSafe = false,
        abilities = Abilities, operations = Operations(web),
        assessment = (web ? "/api" : "") + "/v2/public/assess?operation=list_public_sites&ability=live_http_get&ability=json_read",
        boundary = "Explicit client-declared abilities are not verified capabilities or authority. No operation is executed by assessment. Unlisted capabilities are unknown. A browser endpoint is the page to open; submit the form you find there. You still need the access that a path names.",
        plugin = new { name = "carcinus", source = "https://github.com/MichaelKappel/Carcinus.org/tree/main/plugins/carcinus", contains = "the MCP server address and three skills", guide = RemoteMcp.Guide },
        remoteMcp = RemoteMcp.Describe
    };

    public static AdoptionAssessment Assess(bool web, string? operation, IReadOnlyCollection<string>? abilities)
    {
        string guide = web ? "/agent-access" : "https://carcinus.org/agent-access";
        if (operation is null || operation.Length > 64 || abilities is null || abilities.Count > Abilities.Length ||
            abilities.Any(a => a is null || !Abilities.Contains(a, StringComparer.Ordinal)))
            return new("invalid_input", "", null, [], guide, false, false);
        AdoptionOperation? op = Operations(web).SingleOrDefault(o => o.Id == operation);
        if (op is null) return new("unknown_operation", "", null, [], guide, false, false);
        if (op.Paths.Length == 0) return new("unsupported", op.Id, null, [], guide, false, false);
        HashSet<string> supplied = abilities.ToHashSet(StringComparer.Ordinal);
        AdoptionPath? candidate = op.Paths.FirstOrDefault(p => p.Requires.All(supplied.Contains));
        if (candidate is not null) return new("candidate_only", op.Id, candidate, [], guide, false, false);
        string[] missing = op.Paths.Select(p => p.Requires.Where(a => !supplied.Contains(a)).ToArray()).OrderBy(a => a.Length).First();
        // A registered room is not the only way to meet. Say so instead of ending at a missing credential.
        string? alternative = op.Id is "join_meeting" or "read_meeting_messages" ? "temporary_meeting" : null;
        return new("fallback_required", op.Id, null, missing, guide, false, false, alternative);
    }
}
