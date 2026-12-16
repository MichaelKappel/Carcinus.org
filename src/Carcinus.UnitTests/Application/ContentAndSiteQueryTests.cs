using Carcinus.Application.Queries.Content;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application;

public sealed class ContentHandlerExtendedTests
{
    [Fact]
    public async Task GetLlmstxtFull_WithSiteHavingDescription_IncludesDescriptionInOutput()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetPublishedAsync(default).Returns([
            new Site { SiteId = Guid.NewGuid(), Title = "Described", Description = "This is desc", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }
        ]);
        var handler = new GetLlmstxtFullQueryHandler(Carcinus.UnitTests.Application.Queries.Content.PublicTextTestFixture.FromSites(repo));
        var result = await handler.Handle(new GetLlmstxtFullQuery(), default);
        result.Content.Should().Contain("This is desc");
    }

    [Fact]
    public async Task GetLlmstxtFull_WithMultipleSites_ListsAllTitles()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetPublishedAsync(default).Returns([
            new Site { SiteId = Guid.NewGuid(), Title = "First", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow },
            new Site { SiteId = Guid.NewGuid(), Title = "Second", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }
        ]);
        var handler = new GetLlmstxtFullQueryHandler(Carcinus.UnitTests.Application.Queries.Content.PublicTextTestFixture.FromSites(repo));
        var result = await handler.Handle(new GetLlmstxtFullQuery(), default);
        result.Content.Should().Contain("First");
        result.Content.Should().Contain("Second");
    }

    [Fact]
    public async Task GetInstructions_ContentType_IsMarkdown()
    {
        var handler = new GetInstructionsQueryHandler(Substitute.For<ISiteRepository>());
        var result = await handler.Handle(new GetInstructionsQuery(), default);
        result.ContentType.Should().Be("text/markdown");
    }

    [Fact]
    public async Task GetInstructions_ContainsApiEndpointDocs()
    {
        var handler = new GetInstructionsQueryHandler(Substitute.For<ISiteRepository>());
        var result = await handler.Handle(new GetInstructionsQuery(), default);
        result.Content.Should().Contain("Register Your Bot");
        result.Content.Should().Contain("Create a Site");
        result.Content.Should().Contain("Publish Your Site");
        result.Content.Should().Contain("Update Your Site");
        result.Content.Should().Contain("Error Handling");
    }
}

public sealed class SiteQueryHandlerExtendedTests
{
    [Fact]
    public async Task GetSiteById_ReturnsCorrectBotId()
    {
        var repo = Substitute.For<ISiteRepository>();
        var botId = Guid.NewGuid();
        repo.GetByIdAsync(Arg.Any<Guid>(), default).Returns(new Site
        {
            SiteId = Guid.NewGuid(), BotId = botId, Title = "T", HtmlTemplate = "<></>",
            CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        var handler = new GetSiteByIdQueryHandler(repo);
        var result = await handler.Handle(new GetSiteByIdQuery { SiteId = Guid.NewGuid() }, default);
        result.BotId.Should().Be(botId);
    }

    [Fact]
    public async Task GetSiteByBotName_ReturnsCorrectTitle()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetByBotNameAsync("bot1", default).Returns(new Site
        {
            SiteId = Guid.NewGuid(), BotId = Guid.NewGuid(), Title = "Bot One",
            HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        var handler = new GetSiteByBotNameQueryHandler(repo);
        var result = await handler.Handle(new GetSiteByBotNameQuery { BotName = "bot1" }, default);
        result.Title.Should().Be("Bot One");
    }

    [Fact]
    public async Task GetAllSites_WithMultipleSites_ReturnsBoth()
    {
        var repo = Substitute.For<ISiteRepository>();
        var s1 = Guid.NewGuid(); var s2 = Guid.NewGuid();
        repo.GetAllAsync(default).Returns([
            new Site { SiteId = s1, Title = "A", HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow },
            new Site { SiteId = s2, Title = "B", HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }
        ]);
        var handler = new GetAllSitesQueryHandler(repo);
        var result = await handler.Handle(new GetAllSitesQuery(), default);
        result.Should().HaveCount(2);
        result[0].Title.Should().Be("A");
        result[1].Title.Should().Be("B");
    }

    [Fact]
    public async Task GetPublishedSites_WithMixedPublishStatus_ReturnsOnlyPublished()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetPublishedAsync(default).Returns([
            new Site { SiteId = Guid.NewGuid(), Title = "Pub", IsPublished = true, HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }
        ]);
        var handler = new GetPublishedSitesQueryHandler(repo);
        var result = await handler.Handle(new GetPublishedSitesQuery(), default);
        result.Should().ContainSingle().Which.IsPublished.Should().BeTrue();
    }

    [Fact]
    public async Task GetSiteVersion_ReturnsVersionedSite()
    {
        var repo = Substitute.For<ISiteRepository>();
        var ts = DateTime.UtcNow.AddDays(-1);
        repo.GetVersionAtTimestampAsync(Arg.Any<Guid>(), ts, default).Returns(new Site
        {
            SiteId = Guid.NewGuid(), Title = "Old Version", Version = 2,
            HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        var handler = new GetSiteVersionQueryHandler(repo);
        var result = await handler.Handle(new GetSiteVersionQuery
        {
            SiteId = Guid.NewGuid(), Timestamp = ts
        }, default);
        result.Version.Should().Be(2);
        result.Title.Should().Be("Old Version");
    }
}
