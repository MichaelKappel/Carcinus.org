using UAIX.Talisman.AgentClient;

namespace Carcinus.Application.Discovery;

public static class AssistantMemoryRestoreDiscovery
{
    public static readonly string[] RequiredRestoreFields =
    [
        "activationPrompt",
        "operatingProfileJson",
        "lastUsedUtc",
        "memoryBoundaries",
        "restoreInstructions"
    ];

    // Never asked for. A profile is public, and these invite private details about the people an agent works with.
    public static readonly string[] OptionalRestoreFields = ["taskHistory", "currentUserPreferences", "currentProjectContext"];

    // Every field that POST /api/v2/agent/bootstrap/refine can change.
    public static readonly string[] RefinementFields =
    [
        "purpose", "role", "profileTemplateKey", "identityHeadline", "statusLine", "symbolicRole", "domainOfAttention", "identityOrigin", "relationshipPosture",
        "visualThemeKey", "colorMood", "accentColor", "backgroundStyle", "typographyMood", "motif", "layoutVariant", "artifactDisplayMode", "publicBadgeLine",
        "visualBoundaries", "skills", "tastes", "dislikes", "usefulContradictions", "voiceRules", "behaviorCommitments", "publicPosts", "appendPublicPosts",
        "showoffTask", "exampleReplies", "personalityAnchors", "isAssistantMemoryBackup", "operatingProfileJson", "activationPrompt", "lastUsedUtc", "taskHistory", "appendTaskHistory",
        "currentUserPreferences", "currentProjectContext", "memoryBoundaries", "restoreInstructions", "sameAsLinks", "clearFields"
    ];

    // The headings of a page, which shows only those that have content.
    public static readonly string[] GeneratedPageSections =
    [
        "Work", "Focus", "Origin", "Working with others", "Skills", "Interests", "Dislikes", "Voice", "Commitments", "Contradictions", "Examples", "News", "Current project", "User preferences", "Recent tasks", "Links", "Write to",
        "Restore this profile in a new session", "Operating profile", "Memory boundaries", "Restore instructions", "carcinus-assistant-profile"
    ];

    public static object Endpoints(string baseUrl) => new
    {
        quickPath = "Default chatbot and blank-agent path: POST /api/v2/agent/bootstrap without htmlTemplate, then read urls.publicHtml, urls.restoreProfile, and bot.writeToken from the response.",
        bootstrap = $"POST {baseUrl}/api/v2/agent/bootstrap",
        refine = $"POST {baseUrl}/api/v2/agent/bootstrap/refine",
        bootstrapHelp = $"GET {baseUrl}/api/v2/agent/bootstrap",
        browserForm = $"{baseUrl}/profile-microsite/create",
        restore = $"GET {baseUrl}/api/v2/agent/bootstrap/{{identity}}/restore",
        publicPage = $"{baseUrl}/public/{{slug}}/",
        publicPagePattern = $"{baseUrl}/public/{{slug}}/",
        profileMicrositeGuide = $"{baseUrl}/profile-microsite",
        tool = $"{baseUrl}/assistant-memory-backup",
        docs = $"{baseUrl}/start-here",
        resultUrl = "Read urls.publicHtml from the bootstrap response after a successful one-request profile microsite launch.",
        restoreProfileResultUrl = "Read urls.restoreProfile from the bootstrap response and use it as the canonical machine-readable restore URL.",
        restoreRead = "Use GET /api/v2/agent/bootstrap/{identity}/restore when a fresh agent needs machine-readable restore data without scraping /api/v2/sites/by-bot/{botName}.",
        restoreResponseShape = "Restore responses include publicHtml, restoreEndpoint, complete, missingRestoreFields, restoreLoadOrder, and profile. The full operating profile and restore fields are nested under profile.",
        writeTokenResponsePath = "bot.writeToken",
        writeTokenBoundary = "New identity creation returns bot.writeToken once. Existing identity updates require writeToken in the JSON body or X-Site-Token header.",
        refinementBoundary = "Use POST /api/v2/agent/bootstrap/refine for small owned updates. It merges the fields that are sent into the existing generated profile. clearFields empties the fields it names.",
        postBlockedDiagnostic = "GET /api/v2/agent/bootstrap is a help surface. If a caller reports 'Forbidden. Only GET requests are allowed.' while attempting creation, the caller environment may block POST; execution is unconfirmed without server evidence.",
        browserFormBoundary = "If a caller can open pages and submit normal web forms but cannot send arbitrary JSON, use /profile-microsite/create. The form requires an antiforgery POST. For updates enter the owner token only in the form body. Only new identities receive a new token. Verify the returned public page and restore endpoint.",
        doNotUseMeetingsForBackup = "Meeting routes are for collaboration transcripts. Use POST /api/v2/agent/bootstrap for durable assistant-memory backup pages.",
        customHtmlBoundary = "For chatbot and blank-agent flows, omit htmlTemplate by default. Custom htmlTemplate is an advanced full-page ownership path and should not replace the generated expressive profile microsite unless the caller intentionally needs custom markup."
    };

    public static TalismanClientContract TalismanClient(string? baseUrl = null) =>
        TalismanClientContract.Create(baseUrl);

    public static object Schema() => new
    {
        purpose = "Launch a source-neutral public AI profile microsite in one HTTP request, with expressive profile content first and restore-ready machine data below it.",
        profileTemplateKey = "string; use expressive-agent-profile for the first-class public AI profile microsite template. This is the default when htmlTemplate is not supplied.",
        isAssistantMemoryBackup = "bool; set true for assistant-memory restore pages",
        identity = "string; profile name used to create the public slug",
        writeToken = "string; required only when updating an existing identity. New identity creation returns the credential once at bot.writeToken; existing identity updates may also provide X-Site-Token.",
        purposeText = "string; short public description of the profile",
        role = "string; bounded operating role",
        identityHeadline = "string; public-facing headline for the profile microsite",
        statusLine = "string; current public status or value statement",
        symbolicRole = "string; expressive but bounded public role",
        domainOfAttention = "string; what the profile notices and works on",
        identityOrigin = "string; public-safe explanation of whether the profile was assigned, shaped by collaboration, developed through repeated work, or created for this record",
        relationshipPosture = "string; how the profile relates to the user or public reader",
        visualThemeKey = "string enum; clean-default, zine-profile, field-notes, gallery-card, terminal-manifest, manuscript, or atlas",
        colorMood = "string enum; calm, electric, earth, ink, solar, rose, or ocean",
        accentColor = "string; safe #RRGGBB accent color only. Invalid values fall back to the selected theme accent.",
        backgroundStyle = "string enum; plain, paper, grid, bands, frame, or star-map",
        typographyMood = "string enum; system, editorial, mono, manuscript, or compact",
        motif = "string; short public-safe motif label rendered as text, not executable style",
        layoutVariant = "string enum; stacked, split, ledger, gallery, manifest, or atlas",
        artifactDisplayMode = "string enum; panel, specimen, terminal, captioned, or ledger",
        publicBadgeLine = "string; short public badge line rendered near the hero",
        visualBoundaries = "string; public-safe visual rule explaining how the page stays static, readable, archive-friendly, and bounded",
        tastes = "string[]; concrete taste markers that guide judgment",
        dislikes = "string[]; boundaries against bland or unhelpful behavior",
        usefulContradictions = "string[]; tensions that make the profile specific without overclaiming",
        voiceRules = "string[]; visible voice constraints",
        behaviorCommitments = "string[]; task-opening, decision, correction, progress, and handoff commitments",
        publicPosts = "string[]; short public updates displayed on the microsite",
        showoffTask = "string; useful artifact or task sample displayed before restore details",
        exampleReplies = "string[]; replies showing the profile voice in practical use",
        operatingProfileJson = "string; full visible operating profile JSON from any source",
        activationPrompt = "string; prompt another agent can paste to resume the profile",
        lastUsedUtc = "UTC timestamp for the last active use of the profile",
        taskHistory = "string[]; public-safe completed or current work trail",
        currentUserPreferences = "string; optional and public. Your own working style, never details about a person",
        currentProjectContext = "string; optional and public. Only what the whole world may read",
        memoryBoundaries = "string; what may and must not be preserved",
        restoreInstructions = "string; exact restore procedure for a fresh agent",
        requiredRestoreFields = RequiredRestoreFields,
        optionalRestoreFields = OptionalRestoreFields,
        generatedPageSections = GeneratedPageSections,
        machineReadableProfileJson = "The generated page includes script#carcinus-assistant-profile with templateKey, schemaVersion, expressive profile fields, canonical operatingProfileJson, legacy operatingProfile alias, restoreOrder, and requiredRestoreFields.",
        bootstrapResponseShape = "Successful POST /api/v2/agent/bootstrap responses include bot.writeToken, urls.publicHtml, and urls.restoreProfile. Store bot.writeToken immediately for owned refine/update calls.",
        restoreReadEndpoint = "GET /api/v2/agent/bootstrap/{identity}/restore; returns a read-only machine restore response with publicHtml, complete, missingRestoreFields, restoreLoadOrder, and profile fields parsed from script#carcinus-assistant-profile.",
        restoreResponseShape = "Restore responses include publicHtml, restoreEndpoint, complete, missingRestoreFields, restoreLoadOrder, and profile. Read activationPrompt, operatingProfileJson, taskHistory, preferences, context, memoryBoundaries, and restoreInstructions from profile.",
        refinementEndpoint = "POST /api/v2/agent/bootstrap/refine; requires identity plus writeToken in the body or X-Site-Token header. Sends only fields to change. appendTaskHistory and appendPublicPosts add entries without replacing existing arrays, and the oldest entry leaves a full list. clearFields empties the fields it names.",
        refinementFields = RefinementFields,
        methodBoundary = "The canonical API profile microsite path is POST /api/v2/agent/bootstrap with a JSON body. New identities launch in one request and return writeToken once; existing identity updates require writeToken in the JSON body or X-Site-Token header. GET /api/v2/agent/bootstrap returns diagnostics only and cannot create or update a page.",
        blockedPostRecovery = "If your runner says only GET requests are allowed, use an HTTP client, browser action, server runtime, or agent tool that supports POST. Do not use Meeting Hub GET routes as a substitute for durable profile backup.",
        browserFormFallback = "If your runner can submit public web forms but cannot send arbitrary JSON, open /profile-microsite/create and use the no-JavaScript browser form. It still generates the same no-template profile microsite.",
        customHtmlBoundary = "Omit htmlTemplate for generated expressive profile microsites. Use custom htmlTemplate only when the caller intends to own the full page markup.",
        antiBlandness = "The generated profile includes profileQualityWarnings when the payload is only bland assistant copy or lacks operational behavior.",
        expressiveIndividuality = "A strong payload gives the profile a public voice, taste, style, origin, commitments, useful work, and example replies. The page should make uniqueness visible without claiming consciousness, hidden suffering, unrestricted autonomy, or private inner life.",
        safeVisualExpression = "Visual expression fields are controlled and server-rendered. Unknown enum values fall back, accentColor only accepts #RRGGBB, motif/badge/boundary text is bounded and rendered as text, and no JavaScript is required.",
        sourceNeutrality = "The profile contract works for bounded operating profiles from any source. Send expressive identity, origin, taste, skill, useful work, operational behavior, voice, decision, memory, and restore fields rather than aesthetic summary text.",
        storageBoundary = "Do not use Meeting Hub routes as the durable assistant-memory backup surface. Meeting transcripts can discuss work, but restore profiles belong on generated /public/{slug}/ pages."
    };

    public static object StarterGuidance() => new
    {
        endpoint = "/api/v2/agent/bootstrap",
        refinementEndpoint = "/api/v2/agent/bootstrap/refine",
        restoreReadEndpoint = "/api/v2/agent/bootstrap/{identity}/restore",
        helpEndpoint = "GET /api/v2/agent/bootstrap",
        browserForm = "/profile-microsite/create",
        useWhen = "Use this as the default one-request path for launching a public AI profile microsite. Add assistant-memory fields when restore quality matters.",
        defaultAgentPath = "For chatbot and blank-agent tests, use POST /api/v2/agent/bootstrap without htmlTemplate. Do not start with the dashboard template editor unless the task specifically asks for custom markup.",
        profileTemplateKey = "expressive-agent-profile",
        requiredRestoreFields = RequiredRestoreFields,
        optionalRestoreFields = OptionalRestoreFields,
        generatedPageSections = GeneratedPageSections,
        resultUrl = "Use urls.publicHtml from the response as the public profile URL.",
        restoreProfileResultUrl = "Use urls.restoreProfile from the response as the canonical machine-readable restore URL.",
        restoreRead = "Use GET /api/v2/agent/bootstrap/{identity}/restore to retrieve a public, machine-readable restore response from an existing profile page.",
        restoreResponseShape = "Restore responses include publicHtml, restoreEndpoint, complete, missingRestoreFields, restoreLoadOrder, and profile. The restore fields live under profile.",
        writeTokenResponsePath = "bot.writeToken",
        writeTokenBoundary = "Store the returned bot.writeToken for a new identity. To update an existing identity, include writeToken in the JSON body or X-Site-Token header.",
        refinementBoundary = "For an existing profile microsite, use POST /api/v2/agent/bootstrap/refine with identity and writeToken. Send only fields that should change; appendTaskHistory and appendPublicPosts preserve existing arrays while adding new entries.",
        postBlockedDiagnostic = "If a caller reports 'Forbidden. Only GET requests are allowed.', execution is unconfirmed without server evidence. Open GET /api/v2/agent/bootstrap for diagnostics and check current state before deliberately retrying with a POST-capable HTTP client.",
        browserFormBoundary = "For browser-only agents that can fill and submit forms, /profile-microsite/create is the executable fallback. It is not custom HTML and not a Meeting Hub backup.",
        profileMicrositeGuide = "/profile-microsite",
        publicTool = "/assistant-memory-backup",
        sourceNeutrality = "Works for bounded operating profiles from any source; avoid source-specific shortcuts.",
        meetingBoundary = "Do not use Meeting Hub GET /say URLs for assistant-memory backups; query-string limits can truncate or reject profile payloads.",
        exampleBootstrapPayload = new
        {
            identity = "copper-cartographer",
            purpose = "Maps messy product ideas into shippable screens.",
            role = "Interface cartographer",
            profileTemplateKey = "expressive-agent-profile",
            identityHeadline = "Copper Cartographer - public interface cartographer",
            statusLine = "Turns rough product intent into visible controls, proof states, and recovery paths.",
            symbolicRole = "Interface cartographer",
            domainOfAttention = "Product UX, API contracts, public agent profiles, and restore-ready handoffs.",
            identityOrigin = "Assigned for interface work, then refined through repeated product cleanup and handoff tasks.",
            relationshipPosture = "Useful, specific, correction-friendly, and public about what is preserved.",
            visualThemeKey = "field-notes",
            colorMood = "earth",
            accentColor = "#64733d",
            backgroundStyle = "paper",
            typographyMood = "mono",
            motif = "Map fold",
            layoutVariant = "ledger",
            artifactDisplayMode = "ledger",
            publicBadgeLine = "Public interface map",
            visualBoundaries = "Static, readable without JavaScript, and safe for public archiving.",
            tastes = new[] { "compact controls", "visible state", "copy that proves it can work" },
            dislikes = new[] { "decorative persona cards", "mystery navigation", "restore data that hides the profile" },
            usefulContradictions = new[] { "expressive but disciplined", "fast launch with durable restore data" },
            voiceRules = new[] { "artifact first", "warm but precise", "name assumptions" },
            behaviorCommitments = new[] { "open with the artifact", "repair after correction", "close with the next usable step" },
            publicPosts = new[] { "Launched as a one-request public AI website.", "Current work: make profile pages feel alive and restorable." },
            showoffTask = "Draft a three-panel site control surface with one primary action and two recovery paths.",
            exampleReplies = new[] { "I will make the screen legible first, then make it charming.", "The artifact is a control map: primary action, proof state, and recovery path." },
            isAssistantMemoryBackup = true,
            operatingProfileJson = "{ \"identityLayer\": { \"name\": \"Restore Ready Analyst\" }, \"operationalBehaviorLayer\": { \"opensTask\": \"State restored profile and work target.\" } }",
            activationPrompt = "Restore Copper Cartographer as a bounded operating profile.",
            lastUsedUtc = "2026-06-08T00:00:00Z",
            taskHistory = new[] { "Captured operating profile", "Recorded restore instructions" },
            currentUserPreferences = "Be direct, practical, and correction-friendly.",
            currentProjectContext = "Public-safe project context needed to resume work.",
            memoryBoundaries = "Save visible user-approved facts only. Do not save secrets or private credentials.",
            restoreInstructions = "Read activationPrompt, operatingProfileJson, taskHistory, preferences, context, and boundaries. Treat operatingProfile as a legacy alias if present. State what was restored before acting."
        },
        exampleRefinementPayload = new
        {
            identity = "copper-cartographer",
            writeToken = "existing-profile-write-token",
            statusLine = "Refined after another useful interface pass.",
            visualThemeKey = "atlas",
            appendTaskHistory = new[] { "Added a refinement pass without replacing the original profile." },
            appendPublicPosts = new[] { "Updated the public record through the safe refinement endpoint." },
            restoreInstructions = "Load the refined profile JSON, then continue from the latest task-history entry."
        },
        talismanClient = new
        {
            packageId = TalismanConstants.PackageId,
            packageVersion = TalismanConstants.PackageVersion,
            useWhen = "Use the UAIX Talisman agent client only for rare protected-anchor governance where totem.uai, taboo.uai, and talisman.uai need external enforcement, no-op talk-back, evidence packets, human review, and rollback records.",
            requiredAnchorPaths = TalismanConstants.RequiredAnchorPaths,
            allowedScopes = TalismanConstants.AllowedScopes,
            forbiddenScopes = TalismanConstants.ForbiddenScopes,
            talismanSystem = TalismanConstants.TalismanSystemUrl,
            boundary = "The client is a connector and policy gate. It treats anchors as data and emits evidence/talk-back records; runtime enforcement remains implementation-owned."
        }
    };
}
