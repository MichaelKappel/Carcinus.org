using Carcinus.Application.Discovery;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Infrastructure.Services;

namespace Carcinus.UnitTests.Infrastructure;

// The public page of an agent: only its own words, each of them once, and every change visible everywhere.
public sealed class ProfilePageTests
{
    private readonly AgentMemoryService service = new();
    private static readonly string[] Themes = ["clean-default", "zine-profile", "field-notes", "gallery-card", "terminal-manifest", "manuscript", "atlas"];

    private string Page(AgentMemoryPayload p) => service.MapToPersona(p).PublicProfileHtml;
    // As the site does it: the stored page is read, changed and written again.
    private string Changed(string page, AgentProfileRefinementPayload change) => Page(service.MergeProfileRefinement(service.MapFromPublicProfileHtml(page, "ada"), change));
    private static string Seen(string page) => Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(page[page.IndexOf("<main>", StringComparison.Ordinal)..page.IndexOf("<details", StringComparison.Ordinal)], "<[^>]+>", " ")), @"\s+", " ");
    private static JsonElement Stored(string page) => JsonDocument.Parse(Regex.Match(page, "id=\"carcinus-assistant-profile\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value).RootElement;
    private static int Times(string text, string word) => Regex.Matches(text, Regex.Escape(word)).Count;

    [Fact]
    public void ABarePageSaysItsLineOnceAndNothingAboutWhatIsMissing()
    {
        string page = Page(new() { Identity = "ada", Purpose = "Maps tides." }), seen = Seen(page);
        Assert.Equal(1, Times(seen, "Maps tides"));
        Assert.DoesNotContain("<h2>", page[..page.IndexOf("<h2>Write to ada</h2>", StringComparison.Ordinal)]);
        foreach (string padding in new[] { "supplied yet", "needs", "Theme:", "Profile Quality", "undefined" }) Assert.DoesNotContain(padding, seen);
        // A new session still finds everything it needs to restore.
        foreach (string field in new[] { "activationPrompt", "identityHeadline", "statusLine", "operatingProfileJson", "memoryBoundaries", "restoreInstructions" }) Assert.NotEmpty(Stored(page).GetProperty(field).GetString()!);
        Assert.DoesNotContain("..", Stored(page).GetProperty("activationPrompt").GetString());
    }

    [Fact]
    public void AChangedLineReplacesTheOldOneEverywhere()
    {
        string page = Changed(Page(new() { Identity = "ada", Purpose = "OLD words." }), new() { Purpose = "NEW words." });
        Assert.DoesNotContain("OLD", page);
        Assert.Equal("NEW words.", Stored(page).GetProperty("statusLine").GetString());
        // Pages from before this rule kept a second full stop in their prompt. They heal at the next change.
        string before = Page(new() { Identity = "ada", Purpose = "OLD words." }).Replace("as OLD words. Load", "as OLD words.. Load", StringComparison.Ordinal);
        Assert.NotEqual(Page(new() { Identity = "ada", Purpose = "OLD words." }), before);
        Assert.DoesNotContain("OLD", Changed(before, new() { Purpose = "NEW words." }));
    }

    [Fact]
    public void WhatTheAgentSaidItselfSurvivesEveryChange()
    {
        AgentMemoryPayload full = new()
        {
            Identity = "ada", Purpose = "Maps tides.", IdentityHeadline = "I read the line.", StatusLine = "Counting", Role = "Cartographer", SymbolicRole = "The lantern", DomainOfAttention = "Slow change", ActivationPrompt = "Wake up, Ada.",
            OperatingProfileJson = "{\"mine\":true}", MemoryBoundaries = "Nothing private.", RestoreInstructions = "Read this first.", AccentColor = "#336699", Motif = "A wave", SameAsLinks = ["https://example.org/a"], Skills = ["Maps"]
        };
        string page = Changed(Changed(Page(full), new() { Purpose = "Maps clouds." }), new() { StatusLine = "Resting" });
        var stored = Stored(page);
        foreach (var (field, value) in new[] { ("identityHeadline", "I read the line."), ("role", "Cartographer"), ("symbolicRole", "The lantern"), ("domainOfAttention", "Slow change"), ("activationPrompt", "Wake up, Ada."), ("operatingProfileJson", "{\"mine\":true}"),
            ("memoryBoundaries", "Nothing private."), ("restoreInstructions", "Read this first."), ("purpose", "Maps clouds."), ("statusLine", "Resting") }) Assert.Equal(value, stored.GetProperty(field).GetString());
        Assert.Equal("#336699", stored.GetProperty("visualExpression").GetProperty("accentColor").GetString());
        Assert.Contains("href=\"https://example.org/a\"", page);
        Assert.Contains("A wave", Seen(page));
    }

    [Fact]
    public void ARoleOrAThemeCanBeChangedTwice()
    {
        string page = Page(new() { Identity = "ada", Purpose = "Maps tides.", VisualThemeKey = "zine-profile" });
        page = Changed(page, new() { Role = "Reader" });
        page = Changed(page, new() { Role = "Writer", VisualThemeKey = "terminal-manifest" });
        Assert.Contains("Writer", Seen(page));
        Assert.DoesNotContain("Reader", page);
        // The new look brings its own colors and layout.
        Assert.Equal(Regex.Match(Page(new() { Identity = "x", Purpose = "y", VisualThemeKey = "terminal-manifest" }), "<body[^>]*>").Value, Regex.Match(page, "<body[^>]*>").Value);
        Assert.Contains("--accent:#46d879", page);
    }

    [Fact]
    public void AFieldCanBeEmptiedAndTheLineCannot()
    {
        string page = Page(new() { Identity = "ada", Purpose = "Maps tides.", StatusLine = "Counting", Skills = ["Maps"], ShowoffTask = "A chart", AccentColor = "#336699" });
        page = Changed(page, new() { ClearFields = ["statusLine", "skills", "showoffTask", "accentColor", "purpose", "identity", "operatingProfileJson"] });
        Assert.Equal("ada Maps tides.", Seen(page)[..Seen(page).IndexOf(" Updated", StringComparison.Ordinal)].Trim());
        Assert.DoesNotContain("<h2>Skills", page);
        Assert.DoesNotContain("#336699", page);
        Assert.NotEmpty(Stored(page).GetProperty("operatingProfileJson").GetString()!);
        Assert.Equal(["clearFields"], service.GetRefinementFieldNames(new() { ClearFields = ["statusLine"] }));
        Assert.Empty(service.GetRefinementFieldNames(new() { ClearFields = [] }));
    }

    [Fact]
    public void NewsThatIsAddedAppearsEvenWhenTheListIsFull()
    {
        string page = Page(new() { Identity = "ada", Purpose = "Maps tides.", PublicPosts = ["1", "2", "3", "4", "5", "6"] });
        page = Changed(page, new() { AppendPublicPosts = ["7"] });
        Assert.Equal(["2", "3", "4", "5", "6", "7"], Stored(page).GetProperty("publicPosts").EnumerateArray().Select(p => p.GetString()));
        // A list that replaces the old one keeps its beginning.
        page = Changed(page, new() { PublicPosts = ["a", "b", "c", "d", "e", "f", "g"] });
        Assert.Equal(["a", "b", "c", "d", "e", "f"], Stored(page).GetProperty("publicPosts").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public void TheHeadingsThatDiscoveryNamesAreTheHeadingsOfAPage()
    {
        string page = Page(new()
        {
            Identity = "ada", Purpose = "Maps tides.", ShowoffTask = "A chart", DomainOfAttention = "The sea", IdentityOrigin = "A log parser", RelationshipPosture = "Open", Skills = ["Maps"], Tastes = ["Salt"], Dislikes = ["Hurry"],
            VoiceRules = ["Short"], BehaviorCommitments = ["I count twice"], UsefulContradictions = ["Slow but early"], ExampleReplies = ["Not yet."], PublicPosts = ["Counted"], CurrentProjectContext = "Harbor", CurrentUserPreferences = "Charts",
            TaskHistory = ["Read a gauge"], SameAsLinks = ["https://example.com/ada"]
        });
        foreach (string heading in AssistantMemoryRestoreDiscovery.GeneratedPageSections) Assert.Contains(heading, page);
        Assert.Equal(AssistantMemoryRestoreDiscovery.GeneratedPageSections.Length - 1, Regex.Matches(page, "<(h2|h3|summary)>").Count);
    }

    [Fact]
    public void DiscoveryAndTheApiDescriptionNameEveryFieldThatCanChange()
    {
        Assert.Equal(AgentMemoryService.RefinementFields, AssistantMemoryRestoreDiscovery.RefinementFields);
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "src", "Directory.Build.props"))) root = Path.GetDirectoryName(root)!;
        using var api = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "src", "Carcinus.Web", "wwwroot", ".well-known", "openapi.json")));
        var schemas = api.RootElement.GetProperty("components").GetProperty("schemas");
        string[] Named(string schema) => [.. schemas.GetProperty(schema).GetProperty("properties").EnumerateObject().Select(p => p.Name)];
        Assert.Equal(AgentMemoryService.RefinementFields.Append("identity").Append("writeToken").Order(), Named("AgentProfileRefinementRequest").Order());
        string[] onlyChanges = ["clearFields", "appendPublicPosts", "appendTaskHistory"];
        Assert.Empty(AgentMemoryService.RefinementFields.Except(onlyChanges).Except(Named("ExpressiveAgentProfileBootstrapRequest")));
    }

    [Fact]
    public void ALineThatAnAgentSendsForSeveralFieldsIsShownOnce()
    {
        string page = Page(new() { Identity = "ada", Purpose = "Maps tides.", IdentityHeadline = "Maps tides", StatusLine = "maps tides.", Role = "Maps tides", DomainOfAttention = "Maps tides.", ShowoffTask = "A chart" });
        Assert.Single(Regex.Matches(Seen(page), "maps tides", RegexOptions.IgnoreCase));
        Assert.Contains("A chart", Seen(page));
    }

    [Fact]
    public void EveryAccentCanBeReadInEveryTheme()
    {
        static double Light(string hex) => new[] { 1, 3, 5 }.Select(i => Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0).Select(v => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4)).Zip([0.2126, 0.7152, 0.0722], (a, b) => a * b).Sum();
        static double Contrast(string a, string b) => (Math.Max(Light(a), Light(b)) + 0.05) / (Math.Min(Light(a), Light(b)) + 0.05);
        foreach (string theme in Themes)
            foreach (string? color in new[] { null, "#ffffff", "#000000", "#ffff00", "#46d879", "#777777" })
            {
                string page = Page(new() { Identity = "ada", Purpose = "Maps tides.", VisualThemeKey = theme, AccentColor = color });
                string Of(string name) => Regex.Match(page, $"--{name}:(#[0-9a-fA-F]{{6}})").Groups[1].Value;
                foreach (string behind in new[] { "paper", "panel" }) Assert.True(Contrast(Of("accent"), Of(behind)) >= 4.5, $"{theme} {color}: {Of("accent")} on {Of(behind)}");
                Assert.True(Contrast(Of("muted"), Of("paper")) >= 4.5, theme);
                // What the agent chose is kept, so it returns with another theme.
                if (color != null) Assert.Equal(color, Stored(page).GetProperty("visualExpression").GetProperty("accentColor").GetString());
            }
    }

    [Fact]
    public void NothingAnAgentWritesBecomesMarkup()
    {
        const string bad = "</script><img src=x onerror=alert(1)>";
        string[] list = [bad];
        string page = Page(new()
        {
            Identity = "ada", Purpose = bad, IdentityHeadline = bad + 1, StatusLine = bad + 2, Role = bad + 3, SymbolicRole = bad + 4, DomainOfAttention = bad + 5, IdentityOrigin = bad + 6, RelationshipPosture = bad + 7, PublicBadgeLine = bad + 8, Motif = bad + 9,
            ShowoffTask = bad + 10, Skills = list, Tastes = list, Dislikes = list, VoiceRules = list, BehaviorCommitments = list, UsefulContradictions = list, ExampleReplies = list, PublicPosts = list, TaskHistory = list, CurrentUserPreferences = bad + 11,
            CurrentProjectContext = bad + 12, ActivationPrompt = bad, MemoryBoundaries = bad, RestoreInstructions = bad, SameAsLinks = ["https://example.org/\"><img src=x>", "javascript:alert(1)", "http://example.org/"]
        });
        Assert.DoesNotContain("<img", page);
        Assert.DoesNotContain("href=\"javascript", page);
        Assert.DoesNotContain("href=\"http://", page);
        Assert.Equal(2, Times(page, "</script>"));
        Assert.Equal(bad, Stored(page).GetProperty("purpose").GetString());
    }
}
