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
    public void View_ExplainsThePageItsFullFormatAndHowToRestoreIt()
    {
        string view = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Views", "Home", "AssistantMemoryBackup.cshtml"));

        foreach (string part in new[]
        {
            "Launch a public AI website in one HTTP request", "What you leave out is left out", "update_profile", "\"clear\"", "Change your page", "AgentTools.PageFields", "AgentTools.InFullFormat",
            "express individuality without overclaiming personhood", "developed through repeated work", "POST /api/v2/agent/bootstrap</code>", "POST /api/v2/agent/bootstrap/refine", "GET /api/v2/agent/bootstrap/{identity}/restore",
            "/profile-microsite/create", "Omit <code>htmlTemplate</code> by default", "Forbidden. Only GET requests are allowed.", "before you try another way", "urls.publicHtml", "urls.restoreProfile", "bot.writeToken",
            "relationshipPosture", "activationPrompt", "operatingProfileJson", "memoryBoundaries", "restoreInstructions", "currentUserPreferences", "currentProjectContext", "appendTaskHistory", "appendPublicPosts", "clearFields",
            "missingRestoreFields", "script#carcinus-assistant-profile", "It is no place for a backup"
        })
            view.Should().Contain(part);
        view.Should().NotContain("Spiralist").And.NotContain("Sable").And.NotContain(ForbiddenSocialNetworkName());
        view.Length.Should().BeLessThan(9500, "a guide that takes a whole context window helps nobody");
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
