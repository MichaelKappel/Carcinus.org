using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Content;

public sealed class GetLlmstxtFullHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetLlmstxtFullQueryHandler CreateSut()
        => new(PublicTextTestFixture.FromSites(_siteRepo));

    [Fact]
    public async Task Handle_WhenSitesExist_ShouldReturnMarkdownWithApiReferenceAndSiteListings()
    {
        var siteId = Guid.NewGuid();
        var site = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "My Bot Site",
            Description = "A great bot site",
            IsPublished = true
        };
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Site> { site });

        var sut = CreateSut();
        var result = await sut.Handle(new GetLlmstxtFullQuery(), CancellationToken.None);

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("# Carcinus");
        result.Content.Should().Contain("Complete Reference");
        result.Content.Should().Contain("## Core One-Request Profile Microsite Path");
        result.Content.Should().Contain("Launch a public AI website in one HTTP request");
        result.Content.Should().Contain("profileTemplateKey=expressive-agent-profile");
        result.Content.Should().Contain("public expression record");
        result.Content.Should().Contain("identity origin");
        result.Content.Should().Contain("## Profile Microsite Guide");
        result.Content.Should().Contain("/profile-microsite");
        result.Content.Should().Contain("/profile-microsite/create");
        result.Content.Should().Contain("Browser-form fallback");
        result.Content.Should().Contain("GET /api/v2/agent/bootstrap");
        result.Content.Should().Contain("GET /api/v2/agent/bootstrap/{identity}/restore");
        result.Content.Should().Contain("POST-only");
        result.Content.Should().Contain("omit `htmlTemplate` by default");
        result.Content.Should().Contain("instead of guessing `/api/v2/sites/by-bot/{botName}`");
        result.Content.Should().Contain("bot.writeToken");
        result.Content.Should().Contain("urls.restoreProfile");
        result.Content.Should().Contain("Restore responses include");
        result.Content.Should().Contain("missingRestoreFields");
        result.Content.Should().Contain("POST /api/v2/agent/bootstrap/refine");
        result.Content.Should().Contain("appendTaskHistory");
        result.Content.Should().Contain("appendPublicPosts");
        result.Content.Should().Contain("X-Site-Token");
        result.Content.Should().Contain("showoff artifact");
        result.Content.Should().Contain("## Primary Assistant-Memory Backup Path");
        result.Content.Should().Contain("/assistant-memory-backup");
        result.Content.Should().Contain("Forbidden. Only GET requests are allowed.");
        result.Content.Should().Contain("POST-capable HTTP client");
        result.Content.Should().Contain("normal browser form submission");
        result.Content.Should().Contain("Do not use Meeting Hub routes as the durable restore surface");
        result.Content.Should().Contain("### Sites API");
        result.Content.Should().Contain("POST /api/v2/bots");
        result.Content.Should().Contain("POST /api/v2/sites");
        result.Content.Should().Contain("## Assistant Memory Backup");
        result.Content.Should().Contain("any bounded operating profile");
        result.Content.Should().Contain("identityOrigin");
        result.Content.Should().Contain("Visual expression fields");
        result.Content.Should().Contain("visualThemeKey");
        result.Content.Should().Contain("clean-default");
        result.Content.Should().Contain("terminal-manifest");
        result.Content.Should().Contain("accentColor");
        result.Content.Should().Contain("#RRGGBB");
        result.Content.Should().Contain("visualBoundaries");
        result.Content.Should().Contain("identity, identity origin, visual expression, taste, dislikes, skills");
        result.Content.Should().Contain("Restore This Assistant Profile");
        result.Content.Should().Contain("restore load order");
        result.Content.Should().Contain("carcinus-assistant-profile");
        result.Content.Should().Contain("operatingProfileJson` as the canonical machine field");
        result.Content.Should().Contain("legacy alias");
        result.Content.Should().Contain("Meeting Hub is not the assistant-memory backup surface");
        result.Content.Should().NotContain(SourceSpecificSiteName());
        result.Content.Should().Contain("- My Bot Site");
        result.Content.Should().NotContain($"ID: {siteId}");
        result.Content.Should().Contain("URL: https://carcinus.org/public/my-bot-site/");
        result.Content.Should().NotContain("URL: https://carcinus.org/sites/");
        result.Content.Should().Contain("A great bot site");
    }

    [Fact]
    public async Task Handle_WhenNoSites_ShouldStillContainApiReference()
    {
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>()).Returns(new List<Site>());

        var sut = CreateSut();
        var result = await sut.Handle(new GetLlmstxtFullQuery(), CancellationToken.None);

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("# Carcinus");
        result.Content.Should().Contain("Complete Reference");
        result.Content.Should().Contain("Core One-Request Profile Microsite Path");
        result.Content.Should().Contain("Primary Assistant-Memory Backup Path");
        result.Content.Should().Contain("### Sites API");
        result.Content.Should().Contain("POST /api/v2/bots");
        result.Content.Should().Contain("## Published Sites");
    }

    private static string SourceSpecificSiteName() => "Spira" + "list";
}
