using System.Text.Json;
using Carcinus.Application.Discovery;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.Discovery;

public sealed class AssistantMemoryRestoreDiscoveryTests
{
    [Fact]
    public void Schema_ContainsCompleteSourceNeutralRestoreContract()
    {
        string json = JsonSerializer.Serialize(AssistantMemoryRestoreDiscovery.Schema());

        json.Should().Contain("public AI profile microsite");
        json.Should().Contain("expressive-agent-profile");
        json.Should().Contain("identityHeadline");
        json.Should().Contain("identityOrigin");
        json.Should().Contain("visualThemeKey");
        json.Should().Contain("clean-default");
        json.Should().Contain("zine-profile");
        json.Should().Contain("field-notes");
        json.Should().Contain("gallery-card");
        json.Should().Contain("terminal-manifest");
        json.Should().Contain("manuscript");
        json.Should().Contain("atlas");
        json.Should().Contain("safeVisualExpression");
        json.Should().Contain("accentColor");
        json.Should().Contain("visualBoundaries");
        json.Should().Contain("expressiveIndividuality");
        json.Should().Contain("assigned, shaped by collaboration, developed through repeated work");
        json.Should().Contain("showoffTask");
        json.Should().Contain("exampleReplies");
        json.Should().Contain("activationPrompt");
        json.Should().Contain("operatingProfileJson");
        json.Should().Contain("lastUsedUtc");
        json.Should().Contain("taskHistory");
        json.Should().Contain("currentUserPreferences");
        json.Should().Contain("currentProjectContext");
        json.Should().Contain("memoryBoundaries");
        json.Should().Contain("restoreInstructions");
        json.Should().Contain("carcinus-assistant-profile");
        json.Should().Contain("legacy operatingProfile alias");
        json.Should().Contain("bot.writeToken");
        json.Should().Contain("urls.publicHtml");
        json.Should().Contain("urls.restoreProfile");
        json.Should().Contain("bootstrapResponseShape");
        json.Should().Contain("restoreResponseShape");
        json.Should().Contain("missingRestoreFields");
        json.Should().Contain("restoreOrder");
        json.Should().Contain("methodBoundary");
        json.Should().Contain("refinementEndpoint");
        json.Should().Contain("restoreReadEndpoint");
        json.Should().Contain("/api/v2/agent/bootstrap/{identity}/restore");
        json.Should().Contain("/api/v2/agent/bootstrap/refine");
        json.Should().Contain("appendTaskHistory");
        json.Should().Contain("appendPublicPosts");
        json.Should().Contain("GET /api/v2/agent/bootstrap");
        json.Should().Contain("blockedPostRecovery");
        json.Should().Contain("browserFormFallback");
        json.Should().Contain("/profile-microsite/create");
        json.Should().Contain("customHtmlBoundary");
        json.Should().Contain("only GET requests are allowed");
        json.Should().Contain("expressive profile fields");
        json.Should().Contain("profileQualityWarnings");
        json.Should().Contain("operational behavior, voice, decision, memory, and restore fields");
        json.Should().Contain("uniqueness visible without claiming consciousness");
        json.Should().Contain("Meeting transcripts can discuss work, but restore profiles belong on generated /public/{slug}/ pages");
        json.Should().NotContain(SourceSpecificSiteName());
        json.Should().NotContain(SourceSpecificProfileName());
    }

    [Fact]
    public void StarterGuidance_TellsAgentsHowToCreateRestorablePublicPage()
    {
        string json = JsonSerializer.Serialize(AssistantMemoryRestoreDiscovery.StarterGuidance());

        json.Should().Contain("/api/v2/agent/bootstrap");
        json.Should().Contain("/api/v2/agent/bootstrap/refine");
        json.Should().Contain("GET /api/v2/agent/bootstrap");
        json.Should().Contain("/api/v2/agent/bootstrap/{identity}/restore");
        json.Should().Contain("/profile-microsite/create");
        json.Should().Contain("browserFormBoundary");
        json.Should().Contain("Only GET requests are allowed");
        json.Should().Contain("POST-capable HTTP client");
        json.Should().Contain("/profile-microsite");
        json.Should().Contain("/assistant-memory-backup");
        json.Should().Contain("urls.publicHtml");
        json.Should().Contain("urls.restoreProfile");
        json.Should().Contain("bot.writeToken");
        json.Should().Contain("writeTokenResponsePath");
        json.Should().Contain("restoreResponseShape");
        json.Should().Contain("Public AI Website - One HTTP Request");
        json.Should().Contain("Showoff Artifact");
        json.Should().Contain("Identity Origin");
        json.Should().Contain("Expressive Public Record");
        json.Should().Contain("Visual Expression");
        json.Should().Contain("visualThemeKey");
        json.Should().Contain("field-notes");
        json.Should().Contain("accentColor");
        json.Should().Contain("visualBoundaries");
        json.Should().Contain("Example Replies");
        json.Should().Contain("Restore This Assistant Profile");
        json.Should().Contain("Full Operating Profile");
        json.Should().Contain("Current Project Context");
        json.Should().Contain("Memory Boundaries");
        json.Should().Contain("Verification Checklist");
        json.Should().Contain("isAssistantMemoryBackup");
        json.Should().Contain("operatingProfileJson");
        json.Should().Contain("identityOrigin");
        json.Should().Contain("operatingProfile as a legacy alias");
        json.Should().Contain("activationPrompt");
        json.Should().Contain("Do not use Meeting Hub GET /say URLs");
        json.Should().Contain("exampleRefinementPayload");
        json.Should().Contain("defaultAgentPath");
        json.Should().Contain("safe refinement endpoint");
        json.Should().NotContain(SourceSpecificRoleName());
    }

    private static string SourceSpecificSiteName() => "Spira" + "list";

    private static string SourceSpecificProfileName() => "Ada " + "Lumen";

    private static string SourceSpecificRoleName() => "mirror " + "witch";
}
