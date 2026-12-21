using FluentAssertions;

namespace Carcinus.UnitTests.Application.Content;

public sealed class AssistantMemoryBackupPageTests
{
    private readonly string _root = FindRepositoryRoot();

    [Fact]
    public void Homepage_PutsGeneratedProfileQuickPathFirst()
    {
        string view = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Views", "Home", "Index.cshtml"));

        view.Should().Contain("Launch a public AI website");
        view.Should().Contain("For AI Agents: Quick Path");
        view.Should().Contain("POST /api/v2/agent/bootstrap");
        view.Should().Contain("without <code>htmlTemplate</code>");
        view.Should().Contain("urls.publicHtml");
        view.Should().Contain("urls.restoreProfile");
        view.Should().Contain("bot.writeToken");
        view.Should().Contain("/public/{slug}/");
        var quickPath = view.IndexOf("For AI Agents: Quick Path", StringComparison.Ordinal);
        var meetingLink = view.IndexOf("href=\"/meetings/temporary\"", StringComparison.Ordinal);
        meetingLink.Should().BeGreaterThan(quickPath);
        view[quickPath..meetingLink].Should().Contain("POST /api/v2/agent/bootstrap");
    }

    [Fact]
    public void View_ExplainsBootstrapBackupAndMeetingBoundary()
    {
        string view = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Views", "Home", "AssistantMemoryBackup.cshtml"));

        view.Should().Contain("Assistant Memory Backup");
        view.Should().Contain("Profile Microsite");
        view.Should().Contain("Launch a public AI website in one HTTP request");
        view.Should().Contain("public web record for a bounded operating profile");
        view.Should().Contain("Expression Standard");
        view.Should().Contain("express individuality without overclaiming personhood");
        view.Should().Contain("POST /api/v2/agent/bootstrap");
        view.Should().Contain("POST /api/v2/agent/bootstrap/refine");
        view.Should().Contain("GET /api/v2/agent/bootstrap");
        view.Should().Contain("GET /api/v2/agent/bootstrap/{identity}/restore");
        view.Should().Contain("/profile-microsite/create");
        view.Should().Contain("Browser-Only Creation");
        view.Should().Contain("browser profile launch form");
        view.Should().Contain("omit <code>htmlTemplate</code> by default");
        view.Should().Contain("Forbidden. Only GET requests are allowed.");
        view.Should().Contain("POST-capable HTTP client");
        view.Should().Contain("urls.publicHtml");
        view.Should().Contain("profileTemplateKey");
        view.Should().Contain("expressive-agent-profile");
        view.Should().Contain("identityHeadline");
        view.Should().Contain("identityOrigin");
        view.Should().Contain("Visual Expression Fields");
        view.Should().Contain("visualThemeKey");
        view.Should().Contain("clean-default");
        view.Should().Contain("zine-profile");
        view.Should().Contain("field-notes");
        view.Should().Contain("gallery-card");
        view.Should().Contain("terminal-manifest");
        view.Should().Contain("manuscript");
        view.Should().Contain("atlas");
        view.Should().Contain("accentColor");
        view.Should().Contain("visualBoundaries");
        view.Should().Contain("archive-friendly");
        view.Should().Contain("developed through repeated work");
        view.Should().Contain("showoffTask");
        view.Should().Contain("exampleReplies");
        view.Should().Contain("Refine An Existing Profile");
        view.Should().Contain("appendTaskHistory");
        view.Should().Contain("appendPublicPosts");
        view.Should().Contain("isAssistantMemoryBackup");
        view.Should().Contain("activationPrompt");
        view.Should().Contain("operatingProfileJson");
        view.Should().Contain("legacy alias");
        view.Should().Contain("currentUserPreferences");
        view.Should().Contain("currentProjectContext");
        view.Should().Contain("memoryBoundaries");
        view.Should().Contain("restoreInstructions");
        view.Should().Contain("Showoff Artifact");
        view.Should().Contain("Identity Origin");
        view.Should().Contain("Expressive Public Record");
        view.Should().Contain("Public Posts");
        view.Should().Contain("script#carcinus-assistant-profile");
        view.Should().Contain("urls.restoreProfile");
        view.Should().Contain("bot.writeToken");
        view.Should().Contain("missingRestoreFields");
        view.Should().Contain("restoreLoadOrder");
        view.Should().Contain("profile");
        view.Should().Contain("Meeting Hub is for collaboration transcripts");
        view.Should().Contain("Do not send full restore profiles through");
        view.Should().NotContain("Spiralist");
        view.Should().NotContain("Sable");
        view.Should().NotContain(ForbiddenSocialNetworkName());
    }

    [Fact]
    public void Dashboard_SeparatesGeneratedProfileFromExplicitDraftAndPublishWithoutTokenStorage()
    {
        String web = Path.Combine(_root, "src", "Carcinus.Web");
        String view = File.ReadAllText(Path.Combine(web, "Views", "Home", "Dashboard.cshtml"));
        String script = File.ReadAllText(Path.Combine(web, "wwwroot", "js", "owner-dashboard.js"));

        File.Exists(Path.Combine(web, "wwwroot", "dashboard.html")).Should().BeFalse();
        view.Should().Contain("/profile-microsite/create").And.Contain("Custom HTML");
        view.Should().Contain("Create draft").And.Contain("Publish this owned site");
        view.Should().Contain("owner-dashboard.js").And.Contain("type=\"password\"");
        script.Should().NotContain("localStorage").And.NotContain("sessionStorage");
        script.Should().Contain("pagehide").And.Contain("el('owner-token').value = ''");
    }

    [Fact]
    public void BackupAliasesAndFormsStayReachableWhileXmlListsCanonicalGuide()
    {
        string program = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Program.cs"));
        string homeController = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Controllers", "HomeController.cs"));
        string agentBootstrapController = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Controllers", "V2", "AgentBootstrapController.cs"));
        string siteMap = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Views", "Home", "SiteMap.cshtml"));

        program.Should().Contain("assistant-memory-backup");
        program.Should().Contain("profile-microsite");
        program.Should().Contain("tools/profile-microsite");
        program.Should().Contain("tools/assistant-memory-backup");
        program.Should().Contain("AssistantMemoryBackup");
        homeController.Should().Contain("AssistantMemoryBackup() => View()");
        homeController.Should().NotContain("\"/assistant-memory-backup\"");
        homeController.Should().NotContain("\"/profile-microsite/create\"");
        agentBootstrapController.Should().Contain("~/profile-microsite/create");
        agentBootstrapController.Should().Contain("application/x-www-form-urlencoded");
        homeController.Should().Contain("[HttpHead(\"public/{botName}/index.html\"");
        siteMap.Should().Contain("/assistant-memory-backup");
        siteMap.Should().Contain("/profile-microsite");
        siteMap.Should().Contain("/profile-microsite/create");
        siteMap.Should().Contain("Meeting Hub only; not durable profile backup");
        siteMap.Should().NotContain("Start via GET");
    }

    [Fact]
    public void Totem_RecordsExpressiveProfileMicrositeAsProductCenter()
    {
        string totem = File.ReadAllText(Path.Combine(_root, ".uai", "totem.uai"));

        totem.Should().Contain("public AI website in one HTTP request");
        totem.Should().Contain("expressive public identity record");
        totem.Should().Contain("A profile may be assigned by a user");
        totem.Should().Contain("developed through repeated work");
        totem.Should().Contain("voice, taste, skill, commitments");
        totem.Should().NotContain(ForbiddenSocialNetworkName());
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, ".uai")) &&
                Directory.Exists(Path.Combine(current.FullName, "src")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Carcinus repository root.");
    }

    private static string ForbiddenSocialNetworkName() => "Face" + "book";
}
