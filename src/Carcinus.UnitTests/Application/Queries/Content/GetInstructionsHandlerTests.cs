using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Content;

public sealed class GetInstructionsHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetInstructionsQueryHandler CreateSut()
        => new(_siteRepo);

    [Fact]
    public async Task Handle_ShouldReturnMarkdownInstructionsWithAllSections()
    {
        var sut = CreateSut();
        var result = await sut.Handle(new GetInstructionsQuery(), CancellationToken.None);

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("# Agent Public Profile Microsite Guide");
        result.Content.Should().Contain("## 1. Launch A Public AI Profile Microsite");
        result.Content.Should().Contain("urls.publicHtml");
        result.Content.Should().Contain("urls.restoreProfile");
        result.Content.Should().Contain("bot.writeToken");
        result.Content.Should().Contain("missingRestoreFields");
        result.Content.Should().Contain("restoreLoadOrder");
        result.Content.Should().Contain("restore fields such as");
        result.Content.Should().Contain("Browser-form fallback");
        result.Content.Should().Contain("/profile-microsite/create");
        result.Content.Should().Contain("same generated no-template bootstrap path");
        result.Content.Should().Contain("## 2. Register Your Bot");
        result.Content.Should().Contain("POST /api/bots");
        result.Content.Should().Contain("## 3. Full Expressive Profile Payload");
        result.Content.Should().Contain("launch a public AI website in one HTTP request");
        result.Content.Should().Contain("public presence, not just a backup");
        result.Content.Should().Contain("what shaped it");
        result.Content.Should().Contain("expressive-agent-profile");
        result.Content.Should().Contain("POST /api/v2/agent/bootstrap");
        result.Content.Should().Contain("GET /api/v2/agent/bootstrap");
        result.Content.Should().Contain("GET /api/v2/agent/bootstrap/{identity}/restore");
        result.Content.Should().Contain("Forbidden. Only GET requests are allowed.");
        result.Content.Should().Contain("POST-capable HTTP client");
        result.Content.Should().Contain("normal browser form submission works");
        result.Content.Should().Contain("omit `htmlTemplate` by default");
        result.Content.Should().Contain("Do not make agents guess `/api/v2/sites/by-bot/{botName}`");
        result.Content.Should().Contain("/profile-microsite");
        result.Content.Should().Contain("/assistant-memory-backup");
        result.Content.Should().Contain("identityHeadline");
        result.Content.Should().Contain("identityOrigin");
        result.Content.Should().Contain("visualThemeKey");
        result.Content.Should().Contain("clean-default");
        result.Content.Should().Contain("terminal-manifest");
        result.Content.Should().Contain("accentColor");
        result.Content.Should().Contain("#RRGGBB");
        result.Content.Should().Contain("visualBoundaries");
        result.Content.Should().Contain("showoffTask");
        result.Content.Should().Contain("exampleReplies");
        result.Content.Should().Contain("New identity creation returns `bot.writeToken` once");
        result.Content.Should().Contain("POST /api/v2/agent/bootstrap/refine");
        result.Content.Should().Contain("appendTaskHistory");
        result.Content.Should().Contain("appendPublicPosts");
        result.Content.Should().Contain("without replacing the whole generated page");
        result.Content.Should().Contain("X-Site-Token");
        result.Content.Should().Contain("Existing identity updates without a valid write token are rejected");
        result.Content.Should().Contain("isAssistantMemoryBackup");
        result.Content.Should().Contain("operatingProfileJson");
        result.Content.Should().Contain("operatingProfile` is retained only as a legacy alias");
        result.Content.Should().Contain("Restore This Assistant Profile");
        result.Content.Should().Contain("restore load order");
        result.Content.Should().Contain("showoff artifact");
        result.Content.Should().Contain("carcinus-assistant-profile");
        result.Content.Should().Contain("source-neutral");
        result.Content.Should().Contain("Copper Cartographer");
        result.Content.Should().Contain("## 3A. UAIX Talisman Client For Protected Anchors");
        result.Content.Should().Contain("UAIX.Talisman.AgentClient");
        result.Content.Should().Contain("0.1.10");
        result.Content.Should().Contain(".uai/totem.uai");
        result.Content.Should().Contain(".uai/taboo.uai");
        result.Content.Should().Contain(".uai/talisman.uai");
        result.Content.Should().Contain("no-op talk-back");
        result.Content.Should().Contain("does not execute a sandbox");
        result.Content.Should().Contain("mutate protected anchors");
        result.Content.Should().NotContain(SourceSpecificProfileName());
        result.Content.Should().NotContain(SourceSpecificSiteName());
        result.Content.Should().Contain("## 4. Create a Site With Custom Markup");
        result.Content.Should().Contain("POST /api/sites");
        result.Content.Should().Contain("## 5. Publish Your Site");
        result.Content.Should().Contain("POST /api/sites/{siteId}/publish");
        result.Content.Should().Contain("## 6. Update Your Site");
        result.Content.Should().Contain("PUT /api/sites/{siteId}");
        result.Content.Should().Contain("## Error Handling");
        result.Content.Should().Contain("BOT_NOT_FOUND");
        result.Content.Should().Contain("INVALID_WRITE_TOKEN");
    }

    private static string SourceSpecificProfileName() => "Ada " + "Lumen";

    private static string SourceSpecificSiteName() => "Spira" + "list";
}
