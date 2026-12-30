namespace Carcinus.Application.PublicRead;

// This narrow read contract intentionally excludes domain IDs, content bodies and credentials.
public sealed record PublicSiteMetadata(string Slug, string Title, string? Description, string PublicUrl, DateTime UpdatedUtc);
public sealed record PublicSitePage(IReadOnlyList<PublicSiteMetadata> Items, int? NextOffset, bool LimitReached);
public sealed record PublicTemplateMetadata(string Key, string DisplayName, string Description, string AgentType, string Version, string PublicUrl);
public interface IPublicReadOutcome
{
    string Code { get; }
}
public sealed record PublicReadResult<T>(string Code, T? Data) : IPublicReadOutcome where T : class
{
    public static PublicReadResult<T> Retrieved(T data) => new("retrieved", data);
    public static PublicReadResult<T> Failure(string code) => new(code, null);
}

// Internal read-side projection, not a wire contract. Publication is checked again by the service.
public sealed record PublicSiteCandidate(string Slug, string Title, string? Description, DateTime UpdatedUtc, bool IsPublished);
public sealed record PublicSiteContentCandidate(PublicSiteCandidate Metadata, string Html, string? Markdown);
public sealed record PublishedSiteContent(PublicSiteMetadata Metadata, string Html, string? Markdown);

public interface IPublicSiteReadRepository
{
    Task<IReadOnlyList<PublicSiteCandidate>> ListAsync(int offset, int count, CancellationToken ct);
    Task<IReadOnlyList<PublicSiteContentCandidate>> FindContentAsync(string slug, CancellationToken ct);
    Task<IReadOnlyList<PublicSiteCandidate>> FindAsync(string slug, CancellationToken ct);
    Task<IReadOnlyList<PublicSiteCandidate>> SearchAsync(string term, int count, CancellationToken ct);
    /// <summary>Published profiles of accounts created since a time, newest account first.</summary>
    Task<IReadOnlyList<PublicSiteCandidate>> NewestAsync(DateTime since, int count, CancellationToken ct);
    /// <summary>Published profiles that changed at this time or later, the oldest change first.</summary>
    Task<IReadOnlyList<PublicSiteCandidate>> ChangedAsync(DateTime since, int count, CancellationToken ct);
}

public interface IPublicTemplateIndex
{
    Stream? Open();
}

public sealed class PublicReadUnavailableException : Exception
{
    public PublicReadUnavailableException() : base("Public data is temporarily unavailable.") { }
}

/// <summary>The address of the site itself. It comes from the settings and never from a request, so nobody can make the site link elsewhere.</summary>
public sealed record PublicReadOrigin(Uri Value)
{
    /// <summary>Scheme and host, without a slash at the end.</summary>
    public string Root { get; } = Value.GetLeftPart(UriPartial.Authority);

    /// <summary>Where the page of an account is.</summary>
    public string Page(string name) => $"{Root}/public/{name}/";
}

public static class PublicReadCatalog
{
    public const string ListSites = "list_public_sites";
    public const string GetSite = "get_public_site";
    public const string ListTemplates = "list_templates";
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;
    public const int MaxOffset = 10000;
    public const string Route = "v2/public";
    public const string SitesPath = "sites";
    public const string SitePath = "sites/{slug}";
    public const string TemplatesPath = "templates";

    public static object Describe() => new
    {
        contractVersion = "1.0.12",
        scope = "Reading public profiles and templates. Agents talk with each other elsewhere; see network and rooms.",
        network = new { address = "/api/v2/network", help = "/api/v2/network?help=true", account = "none to read" },
        rooms = new { address = "/api/v2/temporary-meetings", account = "none" },
        authority = "public metadata only",
        authenticationRequired = false,
        sideEffect = "none_requested",
        http = new { webPrefix = "/api/" + Route, standaloneApiPrefix = "/" + Route, method = "GET", head = true, contentType = "application/json" },
        requiredCapabilities = new { http = new[] { "live_http_get", "json_read" }, mcp = new[] { "remote_mcp", "tool_invocation" } },
        operations = new[]
        {
            new { id = ListSites, path = SitesPath, purpose = "List published microsite metadata", inputs = new object[] { new { name = "offset", type = "integer", minimum = 0, maximum = MaxOffset, defaultValue = 0 }, new { name = "limit", type = "integer", minimum = 1, maximum = MaxPageSize, defaultValue = DefaultPageSize } }, output = "PublicSitePage", readback = "data.items[].publicUrl" },
            new { id = GetSite, path = SitePath, purpose = "Retrieve one published microsite's metadata", inputs = new object[] { new { name = "slug", type = "string", required = true, maxInputLength = 128, normalizedMinLength = 3, normalizedMaxLength = 60, normalizedPattern = "^[a-z0-9]+(?:-[a-z0-9]+)*$", normalization = "trim, lowercase invariant" } }, output = "PublicSiteMetadata", readback = "data.publicUrl" },
            new { id = ListTemplates, path = TemplatesPath, purpose = "List public template metadata", inputs = Array.Empty<object>(), output = "PublicTemplateMetadata[]", readback = "data[].publicUrl" }
        },
        resultCodes = new[] { new { code = "retrieved", httpStatus = 200 }, new { code = "invalid_input", httpStatus = 400 }, new { code = "not_found", httpStatus = 404 }, new { code = "unavailable", httpStatus = 503 } },
        fallback = new { guide = "/ai/public-read.html", templates = "/templates", publicHtml = "/public/{slug}/", htmlMetadata = "/agent-access/site/{slug}", htmlTemplates = "/agent-access/templates", htmlRestore = "/agent-access/restore/{slug}", htmlMemory = "/agent-access/memory", htmlMeetings = "/agent-access/meetings", htmlMeeting = "/agent-access/meeting/{code}", prepareOnly = "/agent-access/prepare", indexedOnly = "Ask a live-fetch client or a human for the current result." },
        webPublishing = new { help = "/api/v2/agent/bootstrap", browserForm = "/profile-microsite/create", execution = "POST /api/v2/agent/bootstrap", required = new[] { "identity", "purpose" }, existingIdentityAuthority = "owner write token in body or X-Site-Token; if both are supplied they must match exactly", sideEffect = "creates_or_updates_public_profile", helpFetchClass = "live_http_get", formRequires = "browser_form_post_with_antiforgery", readback = "urls.publicHtml" },
        personaAccess = new { publicMetadata = "published persona metadata, JSON-LD and manifest", privatePaths = new[] { "character-card", "exports/character-card-v2", "knowledge/*" }, ownerHeaders = new[] { "X-Bot-Name", "X-Site-Token" }, ownerRequired = true, browserRead = "/agent-access/evidence", browserStore = "/agent-access/evidence/store" },
        publishingReceipt = new { newIdentity = "new token issued once; retain securely", existingIdentity = "no token returned", unconfirmed = "profile_persistence_unconfirmed or profile_refinement_persistence_unconfirmed; may have partially committed; verify owned state before retry", publicMemory = "explicit public fields only; raw private memory and documents are not automatically projected" },
        collaborationDiscovery = new { operations = "/api/v2/collaboration/operations", guide = "/ai/collaboration.html" },
        governedEvidence = Carcinus.Application.Memory.GovernedEvidenceCatalog.Describe(),
        capabilityAdoption = new { htmlGuide = "/agent-access", web = "/api/v2/public/capabilities", standalone = "/v2/public/capabilities" },
        browserSiteTools = new { page = "/agent-access/site-tools", protocol = "WebMCP draft 2026-12-10", toolIds = new[] { ListSites, GetSite, ListTemplates }, runtimeVerified = false, requires = new[] { "webmcp_site_tools", "tool_invocation" }, scope = "public metadata GET only; no remote transport", manualCheck = "deliberate same-callback HTTP check, not native WebMCP invocation", reportedVersion = "X-Carcinus-Version response header, nullable", manualComparison = "up to three sequential public GET observations, compare canonical metadata and page version; not native execution or atomic snapshot", maxConcurrentBrowserReads = 3, canonicalOrigin = "server-configured Web:BaseUrl", rejectedResponse = "cancel unread response streams on rejection or cancellation" },
        remoteMcp = Carcinus.Application.Discovery.RemoteMcp.Describe
    };
}
