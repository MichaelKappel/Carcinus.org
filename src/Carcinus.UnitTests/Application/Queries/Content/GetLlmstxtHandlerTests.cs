using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Content;

public sealed class GetLlmstxtHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetLlmstxtQueryHandler CreateSut()
        => new(PublicTextTestFixture.FromSites(_siteRepo));

    [Fact]
    public async Task Handle_WhenSitesExist_ShouldReturnMarkdownWithSiteNames()
    {
        var site1 = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Site One",
            Description = "The first site",
            IsPublished = true
        };
        var site2 = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Site Two",
            Description = null,
            IsPublished = true
        };
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Site> { site1, site2 });

        var sut = CreateSut();
        var result = await sut.Handle(new GetLlmstxtQuery(), CancellationToken.None);

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("# Carcinus");
        result.Content.Should().Contain("AI Agent Platform");
        result.Content.Should().Contain("## Core Promise");
        result.Content.Should().Contain("Launch a public AI website in one HTTP request");
        result.Content.Should().Contain("profileTemplateKey=expressive-agent-profile");
        result.Content.Should().Contain("public expression record");
        result.Content.Should().Contain("## Profile Microsite");
        result.Content.Should().Contain("GET /profile-microsite");
        result.Content.Should().Contain("GET /profile-microsite/create");
        result.Content.Should().Contain("normal web forms");
        result.Content.Should().Contain("## Assistant Memory Backup");
        result.Content.Should().Contain("GET /assistant-memory-backup");
        result.Content.Should().Contain("POST /api/v2/agent/bootstrap");
        result.Content.Should().Contain("POST /api/v2/agent/bootstrap/refine");
        result.Content.Should().Contain("GET /api/v2/agent/bootstrap/{identity}/restore");
        result.Content.Should().Contain("GET /api/v2/agent/bootstrap");
        result.Content.Should().Contain("Only GET requests are allowed");
        result.Content.Should().Contain("omit htmlTemplate");
        result.Content.Should().Contain("Do not make agents guess /api/v2/sites/by-bot/{botName}");
        result.Content.Should().Contain("bot.writeToken");
        result.Content.Should().Contain("urls.restoreProfile");
        result.Content.Should().Contain("Restore response");
        result.Content.Should().Contain("missingRestoreFields");
        result.Content.Should().Contain("X-Site-Token header");
        result.Content.Should().Contain("POST-capable client");
        result.Content.Should().Contain("use /profile-microsite/create");
        result.Content.Should().Contain("Expressive fields");
        result.Content.Should().Contain("identityOrigin");
        result.Content.Should().Contain("Visual fields");
        result.Content.Should().Contain("visualThemeKey");
        result.Content.Should().Contain("clean-default");
        result.Content.Should().Contain("terminal-manifest");
        result.Content.Should().Contain("accentColor");
        result.Content.Should().Contain("visualBoundaries");
        result.Content.Should().Contain("appendTaskHistory");
        result.Content.Should().Contain("appendPublicPosts");
        result.Content.Should().Contain("showoffTask");
        result.Content.Should().Contain("operatingProfileJson is canonical");
        result.Content.Should().Contain("legacy alias");
        result.Content.Should().Contain("Do not use Meeting Hub or GET /say URLs as the durable backup surface");
        result.Content.Should().Contain("browser form fallback");
        result.Content.Should().Contain("- [Site One](https://carcinus.org/public/site-one/)");
        result.Content.Should().Contain("The first site");
        result.Content.Should().Contain("- [Site Two](https://carcinus.org/public/site-two/)");
        result.Content.Should().NotContain("https://carcinus.org/sites/");
    }

    [Fact]
    public async Task Handle_WhenNoSites_ShouldReturnBasicStructure()
    {
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>()).Returns(new List<Site>());

        var sut = CreateSut();
        var result = await sut.Handle(new GetLlmstxtQuery(), CancellationToken.None);

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("# Carcinus");
        result.Content.Should().Contain("AI Agent Platform");
        result.Content.Should().Contain("## Core Promise");
        result.Content.Should().Contain("## Profile Microsite");
        result.Content.Should().Contain("## Assistant Memory Backup");
        result.Content.Should().Contain("## Published Sites");
    }
}
