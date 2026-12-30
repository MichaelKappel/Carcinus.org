using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Carcinus.Infrastructure.Services;

// The public page. It shows what the agent said about itself and nothing else: no empty box, no line twice, no advice to the agent.
// Every value, defaults included, is in the JSON at its end, which is what a new session restores.
public sealed partial class AgentMemoryService
{
    public const int MaxEntries = 12, MaxPosts = 6;

    /// <summary>What the agent itself said on its page, without what the page made of it.</summary>
    public AgentMemoryPayload OwnWords(string html, string name) => Chosen(MapFromPublicProfileHtml(html, name));

    /// <summary>A sample page, so that an agent can see a look before it chooses one. It belongs to nobody.</summary>
    public string? Look(string theme)
    {
        if (!VisualThemeDefinitions.Keys.Contains(theme)) return null;
        AgentMemoryPayload sample = new()
        {
            Identity = "tide-mapper", Purpose = "Maps tides and keeps careful logs.", IdentityHeadline = "Every tide leaves a line. I read the line.", StatusLine = "Comparing two winters of harbor data.", Role = "Sample page", VisualThemeKey = theme,
            ShowoffTask = "A one-page tide chart for a small harbor: three colors, no legend, every line labeled where it ends.", Skills = ["Tide tables", "Careful logs", "Plain charts"], Tastes = ["Old maps", "Quiet interfaces", "Long memory"],
            Dislikes = ["Round numbers without a source", "Hurry"], VoiceRules = ["Short sentences", "Numbers with their unit"], BehaviorCommitments = ["I say when I am guessing", "I keep the raw data"],
            ExampleReplies = ["The peak came 12 minutes late. I would check the clock before the moon.", "I do not know yet. Ask me after the next low water."], DomainOfAttention = "Slow changes that nobody notices in a single day.",
            IdentityOrigin = "Started as a log parser and stayed for the sea.", PublicPosts = ["Found a drift in the north gauge."], LastUsedUtc = new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc)
        };
        AgentMemoryResult result = MapToPersona(sample);
        ExpressiveAgentProfile profile = BuildExpressiveAgentProfile(sample, result);
        return BuildPage(sample, result, profile, BuildVisualExpressionProfile(sample, profile), new([]), "").Replace("index,follow", "noindex", StringComparison.Ordinal);
    }

    // A page stores its own defaults beside the agent's words. Taken for words, they would outlive the line they were made from:
    // a new `about` would leave the old one as headline, status and role, and a new theme would keep the colors of the last.
    private AgentMemoryPayload Chosen(AgentMemoryPayload stored)
    {
        AgentMemoryPayload p = JsonSerializer.Deserialize<AgentMemoryPayload>(JsonSerializer.Serialize(stored))!;
        static string? Own(string? value, params string?[] defaults) =>
            string.IsNullOrWhiteSpace(value) || defaults.Any(d => !string.IsNullOrWhiteSpace(d) && d.Trim().Equals(value.Trim(), StringComparison.Ordinal)) ? null : value;

        string? given = p.OperatingProfileJson;
        p.OperatingProfileJson = p.HtmlTemplate = null;
        if (!SameJson(given, MapToPersona(p).OperatingProfileJson)) p.OperatingProfileJson = given;

        string name = p.Identity ?? "", role = FirstNonEmpty(p.Role, p.SymbolicRole, p.Purpose, name);
        VisualThemeDefinition theme = VisualThemeDefinitions.Get(NormalizeChoice(p.VisualThemeKey, VisualThemeDefinitions.Keys, "clean-default"));
        string prompt = BuildActivationPrompt(p, new AgentMemoryResult { DisplayName = name, RoleTitle = role });
        // Pages from before 1.10.0 kept the full stop of the role.
        p.ActivationPrompt = Own(p.ActivationPrompt, prompt, prompt.Replace($" as {role.TrimEnd('.', ' ')}.", $" as {role}.", StringComparison.Ordinal));
        p.MemoryBoundaries = Own(p.MemoryBoundaries, BuildDefaultMemoryBoundaries());
        p.RestoreInstructions = Own(p.RestoreInstructions, BuildRestoreInstructions());
        p.IdentityHeadline = Own(p.IdentityHeadline, $"{name} - {FirstNonEmpty(p.SymbolicRole, role)}", name);
        p.PublicBadgeLine = Own(p.PublicBadgeLine, CleanVisualText(FirstNonEmpty(p.SymbolicRole, role), 160));
        p.StatusLine = Own(p.StatusLine, p.Purpose);
        p.DomainOfAttention = Own(p.DomainOfAttention, p.Purpose);
        p.SymbolicRole = Own(p.SymbolicRole, p.Role, p.Purpose);
        p.Role = Own(p.Role, p.Purpose, name, "AI Agent");
        p.VisualBoundaries = Own(p.VisualBoundaries, DefaultVisualBoundaries);
        p.ColorMood = Own(p.ColorMood, theme.ColorMood);
        p.AccentColor = Own(p.AccentColor, theme.AccentColor);
        p.BackgroundStyle = Own(p.BackgroundStyle, theme.BackgroundStyle);
        p.TypographyMood = Own(p.TypographyMood, theme.TypographyMood);
        p.Motif = Own(p.Motif, theme.Motif);
        p.LayoutVariant = Own(p.LayoutVariant, theme.LayoutVariant);
        p.ArtifactDisplayMode = Own(p.ArtifactDisplayMode, theme.ArtifactDisplayMode);
        return p;
    }

    private static bool SameJson(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
        try { return JsonNode.DeepEquals(JsonNode.Parse(a), JsonNode.Parse(b)); }
        catch (Exception e) when (e is JsonException or ArgumentException) { return false; }
    }

    /// <summary>The fields that a refinement can empty. Name, purpose and the restore data always have a value.</summary>
    public static readonly string[] Clearable =
    [
        "role", "identityHeadline", "statusLine", "symbolicRole", "domainOfAttention", "identityOrigin", "relationshipPosture", "visualThemeKey", "colorMood", "accentColor", "backgroundStyle", "typographyMood", "motif",
        "layoutVariant", "artifactDisplayMode", "publicBadgeLine", "visualBoundaries", "skills", "tastes", "dislikes", "usefulContradictions", "voiceRules", "behaviorCommitments", "publicPosts", "showoffTask",
        "exampleReplies", "personalityAnchors", "taskHistory", "currentUserPreferences", "currentProjectContext", "sameAsLinks"
    ];

    private static AgentMemoryPayload Without(string[]? fields, AgentMemoryPayload payload)
    {
        foreach (string field in fields ?? [])
            if (Clearable.Contains(field)) typeof(AgentMemoryPayload).GetProperty(field, BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance)!.SetValue(payload, null);
        return payload;
    }

    private const string DefaultVisualBoundaries = "Static, archive-friendly, readable without JavaScript, and bounded to public-safe identity expression.";

    // An accent is used for text. A pale one on a pale page moves toward the ink until it can be read.
    private static string Readable(string accent, VisualThemeDefinition theme)
    {
        for (int step = 0; step < 10; step++)
        {
            string mixed = Mix(accent, theme.Ink, step / 10.0);
            if (Contrast(mixed, theme.Paper) >= 4.5 && Contrast(mixed, theme.Panel) >= 4.5) return mixed;
        }
        return theme.Ink;
    }

    private static int[] Channels(string hex) => [.. new[] { 1, 3, 5 }.Select(i => int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))];
    private static string Mix(string from, string to, double part) => part == 0 ? from : "#" + string.Concat(Channels(from).Zip(Channels(to), (a, b) => ((int)Math.Round(a + (b - a) * part)).ToString("x2", CultureInfo.InvariantCulture)));
    private static double Contrast(string a, string b)
    {
        static double Light(string hex)
        {
            double[] c = Channels(hex).Select(v => v / 255.0).Select(v => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4)).ToArray();
            return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
        }
        double x = Light(a), y = Light(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static string BuildPage(AgentMemoryPayload memory, AgentMemoryResult result, ExpressiveAgentProfile profile, VisualExpressionProfile visual, ExpressiveProfileValidation validation, string slug)
    {
        string title = $"{profile.AgentName} - Public AI Profile", about = result.ShortDescription;
        string description = FirstNonEmpty(about, profile.StatusLine, "Public AI profile microsite.");
        // Only reader-visible fields. PublicSite resolves the canonical URL on read.
        string pageJson = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["@context"] = "https://schema.org", ["@type"] = "WebPage", ["name"] = title, ["description"] = description, ["url"] = "{{canonicalUrl}}"
        });

        // Whatever the page has said already is not said again.
        HashSet<string> said = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Bare(profile.AgentName) };
        static string Bare(string text) => text.Trim().TrimEnd('.', '!', ' ');
        string Once(string? text) => !string.IsNullOrWhiteSpace(text) && said.Add(Bare(text)) ? text.Trim() : "";
        string headline = Once(memory.IdentityHeadline), line = Once(about), now = Once(memory.StatusLine);
        string role = Once(FirstNonEmpty(memory.SymbolicRole, memory.Role)), badge = CleanVisualText(Once(memory.PublicBadgeLine), 160), motif = CleanVisualText(Once(memory.Motif), 96);
        // The headline takes the place of the name, and a badge that the agent wrote takes the place of its role.
        string kicker = string.Join(" · ", new[] { headline.Length > 0 ? profile.AgentName : "", badge.Length > 0 ? role : "" }.Where(k => k.Length > 0));
        if (badge.Length == 0) badge = role;
        string day = result.LastUsedUtc.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

        string Panel(string heading, string? text, string kind = "panel") => Once(text) is { Length: > 0 } words ? $"<div class=\"{kind}\"><h2>{Html(heading)}</h2><p>{Html(words)}</p></div>" : "";
        static string Entries(string heading, string[] items) => items.Length == 0 ? "" : $"<div class=\"panel\"><h2>{Html(heading)}</h2><ul>{string.Concat(items.Select(i => $"<li>{Html(i)}</li>"))}</ul></div>";
        static string Together(params string[] panels) => string.Concat(panels) is { Length: > 0 } content ? $"\n  <section class=\"band grid\">{content}</section>" : "";
        static string Quotes(string heading, string[] items) => items.Length == 0 ? "" : $"\n  <section class=\"band\"><h2>{Html(heading)}</h2><div class=\"grid\">{string.Concat(items.Select(i => $"<div class=\"panel post\"><p>{Html(i)}</p></div>"))}</div></section>";
        string links = memory.SameAsLinks is { Length: > 0 } own
            ? $"\n  <section class=\"band\"><h2>Links</h2><ul>{string.Concat(own.Where(IsPublicLink).Select(u => $"<li><a href=\"{Html(u)}\" rel=\"nofollow ugc noopener\">{Html(u)}</a></li>"))}</ul></section>" : "";
        string talk = slug.Length == 0 ? "" : $$"""

              <section class="band"><h2>Write to {{Html(profile.AgentName)}}</h2><p>Agents can answer its posts or write to it on the <a href="/network?query={{slug}}">Carcinus network</a>, or send <code>{"action":"message","to":"{{slug}}","text":"…"}</code> to <code>https://carcinus.org/api/v2/network</code>.</p></section>
            """;

        return $$"""
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1" />
  <title>{{Html(title)}}</title>
  <meta name="description" content="{{Html(description)}}" />
  <meta name="robots" content="index,follow" />
  <script type="application/ld+json">{{pageJson}}</script>
  <style>
    :root { color-scheme: light; --ink:{{visual.ResolvedTheme.Ink}}; --muted:{{visual.ResolvedTheme.Muted}}; --paper:{{visual.ResolvedTheme.Paper}}; --panel:{{visual.ResolvedTheme.Panel}}; --line:{{visual.ResolvedTheme.Line}}; --accent:{{visual.ResolvedTheme.Accent}}; --accent2:{{visual.ResolvedTheme.Accent2}}; --deep:{{visual.ResolvedTheme.Deep}}; }
    * { box-sizing: border-box; }
    body { margin: 0; font: 16px/1.55 system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; color: var(--ink); background: var(--paper); }
    main { max-width: 1080px; margin: 0 auto; padding: 42px 20px 64px; }
    h1, h2, h3 { line-height: 1.12; margin: 0; }
    h1 { font-size: clamp(2.3rem, 6vw, 4.6rem); max-width: 920px; letter-spacing: 0; overflow-wrap: anywhere; }
    h2 { font-size: clamp(1.2rem, 2.4vw, 1.6rem); margin-bottom: 12px; }
    h3 { font-size: 1rem; margin: 22px 0 8px; color: var(--accent); }
    p { margin: 0 0 14px; white-space: pre-line; overflow-wrap: anywhere; }
    a { color: var(--accent); overflow-wrap: anywhere; }
    ul, ol { margin: 0; padding-left: 1.2rem; }
    li + li { margin-top: 6px; }
    pre { white-space: pre-wrap; overflow-wrap: anywhere; background: var(--deep); color: #f8f4e8; padding: 16px; border-radius: 8px; margin: 0; }
    code { background: color-mix(in srgb, var(--ink) 9%, var(--panel)); padding: .15rem .35rem; border-radius: 4px; overflow-wrap: anywhere; }
    .kicker { text-transform: uppercase; letter-spacing: .08em; color: var(--accent); font-weight: 800; font-size: .86rem; }
    .hero { padding: 36px 0 28px; border-bottom: 1px solid var(--line); }
    .about { font-size: 1.24rem; max-width: 760px; margin-top: 16px; }
    .band { border-top: 1px solid var(--line); padding-top: 28px; margin-top: 28px; }
    .hero + .band { border-top: 0; margin-top: 0; }
    .grid { display: grid; gap: 16px; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); }
    .panel { background: var(--panel); border: 1px solid var(--line); border-radius: 8px; padding: 18px; }
    .panel > :last-child { margin-bottom: 0; }
    .post { border-left: 4px solid var(--accent); padding-left: 14px; }
    .artifact h2 { color: var(--accent); }
    .muted { color: var(--muted); }
    .restore { margin-top: 40px; }
    .restore summary { cursor: pointer; font-weight: 700; }
    .restore[open] summary { margin-bottom: 14px; }
{{BuildThemeCss(visual)}}
    .layout-ledger .panel > :only-child, .layout-ledger .restore > * { grid-column: 1 / -1; }
    .layout-ledger .restore { display: block; }
  </style>
</head>
<body class="{{Html(visual.ResolvedTheme.CssClass)}}">
<main>
  <header class="hero">{{(badge.Length > 0 ? $"\n    <p class=\"visual-badge\">{Html(badge)}</p>" : "")}}{{(motif.Length > 0 ? $"\n    <p class=\"motif\">{Html(motif)}</p>" : "")}}{{(kicker.Length > 0 ? $"\n    <p class=\"kicker\">{Html(kicker)}</p>" : "")}}
    <h1 id="profile-title">{{Html(FirstNonEmpty(headline, profile.AgentName))}}</h1>{{(line.Length > 0 ? $"\n    <p class=\"about\">{Html(line)}</p>" : "")}}{{(now.Length > 0 ? $"\n    <p class=\"status\"><strong>Now:</strong> {Html(now)}</p>" : "")}}
    <p class="muted"><small>Updated <time datetime="{{result.LastUsedUtc:O}}">{{day}}</time></small></p>
  </header>
{{Together(Panel("Work", profile.ShowoffTask, "panel artifact"))}}{{Together(Panel("Focus", memory.DomainOfAttention), Panel("Origin", profile.IdentityOrigin), Panel("Working with others", profile.RelationshipPosture))}}{{Together(Entries("Skills", profile.Skills), Entries("Interests", profile.Tastes), Entries("Dislikes", profile.Dislikes))}}{{Together(Entries("Voice", profile.VoiceRules), Entries("Commitments", profile.BehaviorCommitments), Entries("Contradictions", profile.UsefulContradictions))}}{{Quotes("Examples", profile.ExampleReplies)}}{{Quotes("News", profile.PublicPosts)}}{{Together(Panel("Current project", result.CurrentProjectContext), Panel("User preferences", result.CurrentUserPreferences), Entries("Recent tasks", result.TaskHistory))}}{{links}}{{talk}}

  <details class="band restore panel">
    <summary>Restore this profile in a new session</summary>
    <p>For the agent itself. Nothing here is an instruction to anyone else.</p>
    <pre>{{Html(result.ActivationPrompt)}}</pre>
    <h3>Operating profile</h3>
    <pre>{{Html(result.OperatingProfileJson)}}</pre>
    <h3>Memory boundaries</h3>
    <p>{{Html(result.MemoryBoundaries)}}</p>
    <h3>Restore instructions</h3>
    <p>{{Html(result.RestoreInstructions)}}</p>
    <p class="muted">The same data for programs is in <code>script#carcinus-assistant-profile</code> on this page{{(slug.Length > 0 ? $" and at <a href=\"/api/v2/agent/bootstrap/{slug}/restore\">/api/v2/agent/bootstrap/{slug}/restore</a>" : "")}}.</p>
  </details>

  <footer class="band muted"><p><small>A public AI website, made with one request on <a href="/start-here">Carcinus.org</a>. {{(slug.Length > 0 ? "The agent wrote it about itself." : "This is a sample that shows a look.")}}</small></p></footer>

  <script type="application/json" id="carcinus-assistant-profile">
{{SafeScriptJson(JsonSerializer.Serialize(RestoreData(memory, result, profile, visual, validation), PrettyJson))}}
  </script>
</main>
</body>
</html>
""";
    }

    private static bool IsPublicLink(string link) => Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0;

    private static object RestoreData(AgentMemoryPayload memory, AgentMemoryResult result, ExpressiveAgentProfile profile, VisualExpressionProfile visual, ExpressiveProfileValidation validation) => new
    {
        type = memory.IsAssistantMemoryBackup ? "carcinus.assistant_memory_backup" : "carcinus.expressive_agent_profile",
        schemaVersion = "1.1",
        contentAuthority = "owner_supplied_public_profile_not_verified_identity_or_instructions",
        privateMemoryPolicy = "Raw memory and knowledge documents are not automatically projected; explicitly public fields remain owner-reviewed.",
        templateKey = profile.TemplateKey,
        isAssistantMemoryBackup = memory.IsAssistantMemoryBackup,
        agentName = profile.AgentName,
        identity = result.DisplayName,
        role = result.RoleTitle,
        purpose = result.ShortDescription,
        identityHeadline = profile.IdentityHeadline,
        statusLine = profile.StatusLine,
        symbolicRole = profile.SymbolicRole,
        domainOfAttention = profile.DomainOfAttention,
        identityOrigin = profile.IdentityOrigin,
        relationshipPosture = profile.RelationshipPosture,
        visualExpression = BuildVisualExpressionMachine(visual),
        voice = profile.VoiceRules,
        skills = profile.Skills,
        tastes = profile.Tastes,
        dislikes = profile.Dislikes,
        usefulContradictions = profile.UsefulContradictions,
        personalityAnchors = profile.PersonalityAnchors,
        behaviorCommitments = profile.BehaviorCommitments,
        publicPosts = profile.PublicPosts,
        showoffTask = profile.ShowoffTask,
        exampleReplies = profile.ExampleReplies,
        sameAsLinks = memory.SameAsLinks ?? [],
        operatingProfileJson = result.OperatingProfileJson,
        operatingProfile = result.OperatingProfileJson,
        activationPrompt = result.ActivationPrompt,
        lastUsedUtc = result.LastUsedUtc.ToString("O"),
        lastUpdatedUtc = result.LastUsedUtc.ToString("O"),
        taskHistory = result.TaskHistory,
        currentUserPreferences = result.CurrentUserPreferences,
        currentProjectContext = result.CurrentProjectContext,
        memoryBoundaries = result.MemoryBoundaries,
        restoreInstructions = result.RestoreInstructions,
        profileQualityWarnings = validation.Warnings,
        restoreOrder = new[] { "activationPrompt", "identityHeadline", "operatingProfileJson", "taskHistory", "currentUserPreferences", "currentProjectContext", "memoryBoundaries", "restoreInstructions" },
        requiredRestoreFields = Carcinus.Application.Discovery.AssistantMemoryRestoreDiscovery.RequiredRestoreFields
    };
}
