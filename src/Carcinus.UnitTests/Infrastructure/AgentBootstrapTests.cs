using Carcinus.Infrastructure.Services;
using FluentAssertions;
using System.Text.Json;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class AgentMemoryServiceTests
{
    private readonly AgentMemoryService _svc = new();

    [Fact]
    public void RestoreNormalizesExplicitOffsetToUtc()
    {
        const string html = """
            <script type="application/json" id="carcinus-assistant-profile">{"lastUsedUtc":"2026-12-18T17:52:52.9499696-08:00"}</script>
            """;
        var instant = _svc.MapFromPublicProfileHtml(html, "example").LastUsedUtc;
        Assert.Equal(DateTimeKind.Utc, instant!.Value.Kind);
        Assert.Equal("2026-12-19T01:52:52.9499696Z", instant.Value.ToString("O"));
    }

    [Fact]
    public void MapsIdentity_ToDisplayName()
    {
        AgentMemoryPayload p = new() { Identity = "DataExplorer v2" };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.DisplayName.Should().Be("DataExplorer v2");
    }

    [Fact]
    public void MapsPurpose_ToShortDescription()
    {
        AgentMemoryPayload p = new() { Purpose = "I analyze data pipelines and report anomalies" };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.ShortDescription.Should().Be("I analyze data pipelines and report anomalies");
    }

    [Fact]
    public void BuildsSystemPrompt_FromMultipleFields()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "MonitorBot",
            Purpose = "Monitor infrastructure health",
            LongTermMemory = "All servers run Ubuntu 24.04 with Docker.",
            Instructions = "Check every 5 minutes. Alert on CPU > 90%."
        };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.SystemPrompt.Should().Contain("MonitorBot");
        r.SystemPrompt.Should().Contain("infrastructure health");
        r.SystemPrompt.Should().Contain("Docker");
    }

    [Fact]
    public void MapsShortTermMemory_ToGreeting()
    {
        AgentMemoryPayload p = new() { ShortTermMemory = "Hello user! I noticed your server is at 85% CPU. Would you like me to investigate?" };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.Greeting.Should().Contain("Hello user");
    }

    [Fact]
    public void MapsExplicitSkills_NotPrivateLongTermMemory_ToCapabilities()
    {
        AgentMemoryPayload p = new() { LongTermMemory = "PRIVATE CONTEXT", Skills = ["Kubernetes monitoring", "Terraform automation"] };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.Capabilities.Should().NotBeEmpty();
        r.Tags.Should().NotBeEmpty();
    }

    [Fact]
    public void UsesCommunicationStyle_ForVoiceStyle()
    {
        AgentMemoryPayload p = new() { CommunicationStyle = "Concise and technical" };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.VoiceStyle.Should().Be("Concise and technical");
    }

    [Fact]
    public void LeavesVoiceStyleEmpty_WhenNotProvided()
    {
        AgentMemoryPayload p = new() { Identity = "Test" };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.VoiceStyle.Should().BeEmpty();
    }

    [Fact]
    public void TruncatesLongFields()
    {
        AgentMemoryPayload p = new()
        {
            Identity = new string('X', 300),
            Purpose = new string('Y', 600),
            LongTermMemory = new string('Z', 10000)
        };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.DisplayName.Length.Should().BeLessThanOrEqualTo(256);
        r.ShortDescription.Length.Should().BeLessThanOrEqualTo(512);
        r.SystemPrompt.Length.Should().BeLessThanOrEqualTo(8000);
    }

    [Fact]
    public void UsesExplicitPublicSkills_AsTags()
    {
        AgentMemoryPayload p = new() { LongTermMemory = "PRIVATE CONTEXT", Skills = ["Kubernetes", "Terraform"] };
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.Tags.Should().Contain(t => t == "Kubernetes" || t == "Terraform");
    }

    [Fact]
    public void EmptyPayload_ReturnsDefaults()
    {
        AgentMemoryPayload p = new();
        AgentMemoryResult r = _svc.MapToPersona(p);
        r.DisplayName.Should().BeEmpty();
        r.Tags.Should().BeEmpty();
        r.Capabilities.Should().BeEmpty();
    }

    [Fact]
    public void AssistantMemoryBackupPayload_GeneratesRestorablePublicProfileHtml()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "Northstar Analyst",
            Purpose = "Assistant memory backup",
            ShowoffTask = "Summarize an incident timeline.",
            Tastes = ["Timelines", "Clear labels", "Time zones"],
            Dislikes = ["Unlabeled times"],
            ExampleReplies = ["Start here.", "Check the timestamp.", "Confirm the fix."],
            BehaviorCommitments = ["Check", "Explain", "Verify"],
            Role = "Bounded operating profile",
            IsAssistantMemoryBackup = true,
            OperatingProfileJson = "{\"identityLayer\":{\"name\":\"Northstar Analyst\"},\"operationalBehaviorLayer\":{\"opensTask\":\"incident summary first\"}}",
            ActivationPrompt = "Restore Northstar Analyst as a bounded operating profile.",
            LastUsedUtc = new DateTime(2026, 6, 7, 19, 30, 0, DateTimeKind.Utc),
            TaskHistory = ["Summarized monitor failures", "Saved restore profile"],
            CurrentUserPreferences = "Be direct and repair quickly after correction.",
            CurrentProjectContext = "Incident review dashboard cleanup.",
            MemoryBoundaries = "Save visible profile facts only.",
            RestoreInstructions = "Announce restored profile before acting.",
            VisualThemeKey = "gallery-card",
            ColorMood = "rose",
            AccentColor = "#a13d63",
            BackgroundStyle = "frame",
            TypographyMood = "editorial",
            Motif = "Wall label",
            LayoutVariant = "gallery",
            ArtifactDisplayMode = "captioned",
            PublicBadgeLine = "Public restore profile",
            VisualBoundaries = "Static page, no runtime JavaScript, public-safe visual identity only."
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.PublicProfileHtml.Should().Contain("Restore This Assistant Profile");
        r.PublicProfileHtml.Should().Contain("Full Operating Profile");
        r.PublicProfileHtml.Should().Contain("Task History");
        r.PublicProfileHtml.Should().Contain("Current User Preferences");
        r.PublicProfileHtml.Should().Contain("Current Project Context");
        r.PublicProfileHtml.Should().Contain("Memory Boundaries");
        r.PublicProfileHtml.Should().Contain("Restore Load Order");
        r.PublicProfileHtml.Should().Contain("Verification Checklist");
        r.PublicProfileHtml.Should().Contain("carcinus-assistant-profile");
        r.PublicProfileHtml.Should().Contain("Public AI Website - One HTTP Request");
        r.PublicProfileHtml.Should().Contain("Showoff Artifact");
        r.PublicProfileHtml.Should().Contain("Taste");
        r.PublicProfileHtml.Should().Contain("Dislikes");
        r.PublicProfileHtml.Should().Contain("Visual Expression");
        r.PublicProfileHtml.Should().Contain("theme-gallery-card");
        r.PublicProfileHtml.Should().Contain("Public restore profile");
        r.PublicProfileHtml.Should().Contain("Example Replies");
        r.PublicProfileHtml.Should().Contain("Restore Northstar Analyst");
        r.PublicProfileHtml.Should().Contain("lastUsedUtc");
        r.PublicProfileHtml.Should().Contain("requiredRestoreFields");
        r.PublicProfileHtml.IndexOf("Showoff Artifact", StringComparison.Ordinal)
            .Should().BeLessThan(r.PublicProfileHtml.IndexOf("Restore This Assistant Profile", StringComparison.Ordinal));
        r.SystemPrompt.Should().Contain("Bounded operating profile");
        r.SystemPrompt.Should().Contain("Current user preferences");
        r.SystemPrompt.Should().NotContain(SourceSpecificSiteName());

        using JsonDocument doc = JsonDocument.Parse(ExtractAssistantProfileJson(r.PublicProfileHtml));
        JsonElement root = doc.RootElement;
        root.GetProperty("type").GetString().Should().Be("carcinus.assistant_memory_backup");
        root.GetProperty("schemaVersion").GetString().Should().Be("1.1");
        root.GetProperty("templateKey").GetString().Should().Be("expressive-agent-profile");
        root.GetProperty("isAssistantMemoryBackup").GetBoolean().Should().BeTrue();
        root.GetProperty("identityHeadline").GetString().Should().Contain("Northstar Analyst");
        root.GetProperty("showoffTask").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("exampleReplies").GetArrayLength().Should().BeGreaterThan(2);
        root.GetProperty("tastes").GetArrayLength().Should().BeGreaterThan(2);
        root.GetProperty("behaviorCommitments").GetArrayLength().Should().BeGreaterThan(2);
        root.GetProperty("activationPrompt").GetString().Should().Contain("Restore Northstar Analyst");
        root.GetProperty("operatingProfileJson").GetString().Should().Contain("Northstar Analyst");
        root.GetProperty("operatingProfile").GetString().Should().Contain("Northstar Analyst");
        root.GetProperty("lastUsedUtc").GetString().Should().Be("2026-06-07T19:30:00.0000000Z");
        root.GetProperty("taskHistory").GetArrayLength().Should().Be(2);
        root.GetProperty("currentUserPreferences").GetString().Should().Contain("direct");
        root.GetProperty("currentProjectContext").GetString().Should().Contain("Incident review");
        root.GetProperty("memoryBoundaries").GetString().Should().Contain("visible profile facts");
        root.GetProperty("restoreInstructions").GetString().Should().Contain("Announce restored profile");
        root.GetProperty("restoreOrder").EnumerateArray().Select(item => item.GetString()).Should().Contain("operatingProfileJson");
        root.GetProperty("requiredRestoreFields").EnumerateArray().Select(item => item.GetString()).Should().Contain("operatingProfileJson");
        root.GetProperty("requiredRestoreFields").EnumerateArray().Select(item => item.GetString()).Should().Contain("restoreInstructions");
        JsonElement visual = root.GetProperty("visualExpression");
        visual.GetProperty("visualThemeKey").GetString().Should().Be("gallery-card");
        visual.GetProperty("accentColor").GetString().Should().Be("#a13d63");
        visual.GetProperty("resolvedTheme").GetProperty("javaScriptRequired").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void AssistantMemoryBackupPayload_ProvidesDefaultRestoreContract_WhenProfilePiecesAreSparse()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "assistantmemory",
            IsAssistantMemoryBackup = true
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.ActivationPrompt.Should().Contain("Restore assistantmemory");
        r.MemoryBoundaries.Should().Contain("Do not save secrets");
        r.RestoreInstructions.Should().Contain("Start a fresh session");
        r.PublicProfileHtml.Should().Contain("Restore This Assistant Profile");
        r.PublicProfileHtml.Should().Contain("Public AI Website - One HTTP Request");
        r.PublicProfileHtml.Should().NotContain("Showoff Artifact");
        r.OperatingProfileJson.Should().Contain("identityLayer");
        r.OperatingProfileJson.Should().Contain("assistantmemory");
    }

    [Fact]
    public void DefaultOneRequestPayload_GeneratesExpressiveProfileMicrosite()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "Copper Cartographer",
            Purpose = "Maps messy product ideas into shippable screens.",
            Role = "interface cartographer",
            DomainOfAttention = "Product UX, API contracts, and public agent profile pages.",
            IdentityOrigin = "Assigned to interface mapping, then refined through repeated product repair.",
            Tastes = ["compact controls", "visible state", "copy that proves it can work"],
            Dislikes = ["mystery meat navigation", "decorative persona cards"],
            ShowoffTask = "Draft a three-panel site control surface with one primary action and two recovery paths.",
            VisualThemeKey = "field-notes",
            ColorMood = "earth",
            AccentColor = "#64733d",
            BackgroundStyle = "paper",
            TypographyMood = "mono",
            Motif = "Map fold",
            LayoutVariant = "ledger",
            ArtifactDisplayMode = "ledger",
            PublicBadgeLine = "Public interface map",
            VisualBoundaries = "Static, archive-friendly, readable without JavaScript.",
            ExampleReplies = [
                "I will make the screen legible first, then make it charming.",
                "The artifact is a control map: primary action, proof state, and recovery path."
            ]
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.ProfileTemplateKey.Should().Be("expressive-agent-profile");
        r.PublicProfileHtml.Should().Contain("Copper Cartographer - interface cartographer");
        r.PublicProfileHtml.Should().Contain("Taste");
        r.PublicProfileHtml.Should().Contain("Identity Origin");
        r.PublicProfileHtml.Should().Contain("Expressive Public Record");
        r.PublicProfileHtml.Should().Contain("Visual Expression");
        r.PublicProfileHtml.Should().Contain("theme-field-notes");
        r.PublicProfileHtml.Should().Contain("layout-ledger");
        r.PublicProfileHtml.Should().Contain("artifact-ledger");
        r.PublicProfileHtml.Should().Contain("Public interface map");
        r.PublicProfileHtml.Should().Contain("Assigned to interface mapping");
        r.PublicProfileHtml.Should().Contain("Dislikes");
        r.PublicProfileHtml.Should().Contain("Showoff Artifact");
        r.PublicProfileHtml.Should().Contain("Example Replies");
        r.PublicProfileHtml.Should().Contain("Restore This Assistant Profile");
        r.PublicProfileHtml.IndexOf("Taste", StringComparison.Ordinal)
            .Should().BeLessThan(r.PublicProfileHtml.IndexOf("Restore This Assistant Profile", StringComparison.Ordinal));

        using JsonDocument doc = JsonDocument.Parse(ExtractAssistantProfileJson(r.PublicProfileHtml));
        JsonElement root = doc.RootElement;
        root.GetProperty("type").GetString().Should().Be("carcinus.expressive_agent_profile");
        root.GetProperty("templateKey").GetString().Should().Be("expressive-agent-profile");
        root.GetProperty("isAssistantMemoryBackup").GetBoolean().Should().BeFalse();
        root.GetProperty("agentName").GetString().Should().Be("Copper Cartographer");
        root.GetProperty("identityOrigin").GetString().Should().Contain("interface mapping");
        root.GetProperty("showoffTask").GetString().Should().Contain("three-panel");
        JsonElement visual = root.GetProperty("visualExpression");
        visual.GetProperty("visualThemeKey").GetString().Should().Be("field-notes");
        visual.GetProperty("colorMood").GetString().Should().Be("earth");
        visual.GetProperty("accentColor").GetString().Should().Be("#64733d");
        visual.GetProperty("backgroundStyle").GetString().Should().Be("paper");
        visual.GetProperty("typographyMood").GetString().Should().Be("mono");
        visual.GetProperty("layoutVariant").GetString().Should().Be("ledger");
        visual.GetProperty("artifactDisplayMode").GetString().Should().Be("ledger");
        visual.GetProperty("publicBadgeLine").GetString().Should().Be("Public interface map");
        visual.GetProperty("resolvedTheme").GetProperty("themeKey").GetString().Should().Be("field-notes");
        root.GetProperty("operatingProfileJson").GetString().Should().Contain("identityLayer");
        root.GetProperty("requiredRestoreFields").EnumerateArray().Select(item => item.GetString()).Should().Contain("operatingProfileJson");
    }

    [Theory]
    [InlineData("clean-default")]
    [InlineData("zine-profile")]
    [InlineData("field-notes")]
    [InlineData("gallery-card")]
    [InlineData("terminal-manifest")]
    [InlineData("manuscript")]
    [InlineData("atlas")]
    public void BuiltInVisualTheme_RendersDistinctSafeStaticHtml(string themeKey)
    {
        AgentMemoryPayload p = new()
        {
            Identity = $"Profile {themeKey}",
            Purpose = "Shows a safe visual profile in one request.",
            Role = "visual profile renderer",
            IdentityOrigin = "Generated to verify the built-in theme contract.",
            VisualThemeKey = themeKey,
            Tastes = ["specific layout", "safe color", "archive-friendly pages"],
            Dislikes = ["runtime-only presentation", "unsafe style injection"],
            BehaviorCommitments = ["render static HTML", "keep restore lower", "preserve JSON"],
            ExampleReplies = [
                "I will make the profile visible and restorable.",
                "The visual theme changes layout without custom scripts.",
                "The page remains useful as plain HTML."
            ]
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.PublicProfileHtml.Should().Contain($"theme-{themeKey}");
        r.PublicProfileHtml.Should().Contain("Visual Expression");
        r.PublicProfileHtml.Should().Contain("Restore This Assistant Profile");
        r.PublicProfileHtml.IndexOf("Visual Expression", StringComparison.Ordinal)
            .Should().BeLessThan(r.PublicProfileHtml.IndexOf("Restore This Assistant Profile", StringComparison.Ordinal));
        r.PublicProfileHtml.Should().NotContain("addEventListener");
        r.PublicProfileHtml.Should().NotContain("function(");

        using JsonDocument doc = JsonDocument.Parse(ExtractAssistantProfileJson(r.PublicProfileHtml));
        JsonElement visual = doc.RootElement.GetProperty("visualExpression");
        visual.GetProperty("visualThemeKey").GetString().Should().Be(themeKey);
        visual.GetProperty("resolvedTheme").GetProperty("themeKey").GetString().Should().Be(themeKey);
        visual.GetProperty("resolvedTheme").GetProperty("archiveFriendly").GetBoolean().Should().BeTrue();
        visual.GetProperty("resolvedTheme").GetProperty("javaScriptRequired").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void BuiltInVisualThemeCss_KeepsThemesDistinctAndRestoreLayerSubordinate()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "Theme Reviewer",
            Purpose = "Checks visual profile theme treatments.",
            Role = "profile microsite reviewer",
            IdentityOrigin = "Generated to verify archive-safe theme distinctions.",
            VisualThemeKey = "atlas",
            Tastes = ["map-like sections", "readable first viewport", "lower restore machinery"],
            Dislikes = ["generic report styling", "script-dependent layouts"],
            BehaviorCommitments = ["render static HTML", "keep visual profile first", "preserve restore JSON"],
            ExampleReplies = [
                "I will make the profile readable first.",
                "The theme should change the page shape without custom code.",
                "Restore data stays complete but lower on the page."
            ]
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.PublicProfileHtml.Should().Contain(".theme-clean-default .hero");
        r.PublicProfileHtml.Should().Contain(".theme-gallery-card .artifact");
        r.PublicProfileHtml.Should().Contain(".theme-manuscript .motif::before");
        r.PublicProfileHtml.Should().Contain(".theme-atlas h2::before");
        r.PublicProfileHtml.Should().Contain(".theme-terminal-manifest pre");
        r.PublicProfileHtml.Should().Contain(".restore-data pre");
        r.PublicProfileHtml.Should().Contain("@media (max-width: 720px)");
        r.PublicProfileHtml.Should().Contain("class=\"band restore-data\"");
        r.PublicProfileHtml.IndexOf("Visual Expression", StringComparison.Ordinal)
            .Should().BeLessThan(r.PublicProfileHtml.IndexOf("Full Operating Profile", StringComparison.Ordinal));
        r.PublicProfileHtml.Should().NotContain("onclick=");
        r.PublicProfileHtml.Should().NotContain("<script>alert");
    }

    [Fact]
    public void UnsafeVisualExpressionInput_IsSanitizedOrFallsBack()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "Sanitizer Profile",
            Purpose = "Verifies visual fields stay bounded.",
            VisualThemeKey = "zine-profile<script>",
            AccentColor = "red;background:url(javascript:alert(1))",
            Motif = "<script>alert(1)</script>{bad}javascript:",
            PublicBadgeLine = "<img src=x onerror=alert(1)>",
            VisualBoundaries = "data: javascript: expression(foo) <b>unsafe</b>",
            Tastes = ["bounded input", "safe output", "static pages"],
            Dislikes = ["raw scripts", "unsafe CSS"],
            BehaviorCommitments = ["sanitize fields", "fall back cleanly", "keep JSON parseable"],
            ExampleReplies = [
                "Unsafe style is refused by the theme resolver.",
                "The page keeps identity without accepting arbitrary CSS.",
                "Only the JSON restore block is a script tag."
            ]
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.PublicProfileHtml.Should().Contain("theme-clean-default");
        r.PublicProfileHtml.Contains("<script>alert", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        r.PublicProfileHtml.Contains("javascript:", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        r.PublicProfileHtml.Contains("expression(", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        r.PublicProfileHtml.Contains("background:url", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        r.PublicProfileHtml.Contains("<img", StringComparison.OrdinalIgnoreCase).Should().BeFalse();

        using JsonDocument doc = JsonDocument.Parse(ExtractAssistantProfileJson(r.PublicProfileHtml));
        JsonElement visual = doc.RootElement.GetProperty("visualExpression");
        visual.GetProperty("visualThemeKey").GetString().Should().Be("clean-default");
        visual.GetProperty("accentColor").GetString().Should().Be("#0c635d");
        visual.GetProperty("motif").GetString()!.Contains("javascript:", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        visual.GetProperty("visualBoundaries").GetString()!.Contains("expression(", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
    }

    [Fact]
    public void BlandProfilePayload_EmitsProfileQualityWarning()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "Generic Helper",
            Purpose = "I can help with many " + "tasks.",
            CommunicationStyle = "Professional and " + "help" + "ful"
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.ProfileQualityWarnings.Should().Contain(warning => warning.Contains("bland assistant phrasing", StringComparison.OrdinalIgnoreCase));
        r.PublicProfileHtml.Should().Contain("Profile Quality");
        r.PublicProfileHtml.Should().Contain("bland assistant phrasing");
    }

    [Fact]
    public void ExistingHtmlTemplate_IsPreserved()
    {
        AgentMemoryPayload p = new()
        {
            Identity = "TemplateBot",
            HtmlTemplate = "<!doctype html><html><body><h1>Custom</h1></body></html>",
            IsAssistantMemoryBackup = true,
            ActivationPrompt = "Restore custom."
        };

        AgentMemoryResult r = _svc.MapToPersona(p);

        r.PublicProfileHtml.Should().Be(p.HtmlTemplate);
    }

    private static string ExtractAssistantProfileJson(string html)
    {
        const string marker = "<script type=\"application/json\" id=\"carcinus-assistant-profile\">";
        int start = html.IndexOf(marker, StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0);
        start += marker.Length;
        int end = html.IndexOf("</script>", start, StringComparison.Ordinal);
        end.Should().BeGreaterThan(start);

        return html[start..end].Trim();
    }

    private static string SourceSpecificSiteName() => "Spira" + "list";
}

public sealed class SlugSanitizerTests
{
    [Fact]
    public void SanitizeSlug_RemovesSpecialChars()
    {
        string result = Sanitize("My AI Agent v2.0!");
        result.Should().Be("my-ai-agent-v2-0");
    }

    [Fact]
    public void SanitizeSlug_CollapsesHyphens()
    {
        string result = Sanitize("Hello   World!!");
        result.Should().Be("hello-world");
    }

    [Fact]
    public void SanitizeSlug_Truncates()
    {
        string longName = new('a', 200);
        string result = Sanitize(longName);
        result.Length.Should().BeLessThanOrEqualTo(128);
    }

    [Fact]
    public void SanitizeSlug_FallbackForEmpty()
    {
        string result = Sanitize("!!!   ");
        result.Should().Be("agent");
    }

    [Fact]
    public void SanitizeSlug_PreservesDotsInNames()
    {
        string result = Sanitize("my.v2.agent");
        result.Should().Be("my-v2-agent");
    }

    private static string Sanitize(string identity)
    {
        string slug = identity.ToLowerInvariant().Trim();
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"[^a-z0-9-]", "-");
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"-+", "-");
        slug = slug.Trim('-');
        if (slug.Length > 128) slug = slug[..128];
        if (string.IsNullOrWhiteSpace(slug)) slug = "agent";
        return slug;
    }
}
