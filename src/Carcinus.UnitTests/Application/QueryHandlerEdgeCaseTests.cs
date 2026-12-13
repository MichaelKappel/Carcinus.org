using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Queries.Bots;
using Carcinus.Application.Queries.Sites;
using Carcinus.Application.Queries.Content;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application;

public sealed class QueryHandlerEdgeCaseTests
{
    [Fact]
    public async Task GetLlmstxtFull_WithSiteHavingNoDescription_DoesNotIncludeEmptyDesc()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetPublishedAsync(default).Returns([
            new Site { SiteId = Guid.NewGuid(), Title = "NoDesc", Description = null, IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }
        ]);
        var handler = new GetLlmstxtFullQueryHandler(Carcinus.UnitTests.Application.Queries.Content.PublicTextTestFixture.FromSites(repo));
        var result = await handler.Handle(new GetLlmstxtFullQuery(), default);
        result.Content.Should().NotContain("Description: ");
    }

    [Fact]
    public async Task GetSitesMarkdown_WithMultipleSites_ReturnsTableWithBoth()
    {
        var repo = Substitute.For<ISiteRepository>();
        var b1 = Guid.NewGuid(); var b2 = Guid.NewGuid();
        repo.GetPublishedAsync(default).Returns([
            new Site { SiteId = Guid.NewGuid(), BotId = b1, Title = "Alpha", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow },
            new Site { SiteId = Guid.NewGuid(), BotId = b2, Title = "Beta", Description = "Second", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }
        ]);
        var handler = new GetSitesMarkdownQueryHandler(Carcinus.UnitTests.Application.Queries.Content.PublicTextTestFixture.FromSites(repo));
        var result = await handler.Handle(new GetSitesMarkdownQuery(), default);
        result.Content.Should().Contain("Alpha");
        result.Content.Should().Contain("Beta");
    }

    [Fact]
    public async Task GetSiteByBotName_WhenNullDescription_ReturnsNullInDto()
    {
        var repo = Substitute.For<ISiteRepository>();
        var botId = Guid.NewGuid();
        repo.GetByBotNameAsync("nodesc", default).Returns(new Site
        {
            SiteId = Guid.NewGuid(), BotId = botId, Title = "X",
            Description = null, MarkdownContent = null,
            HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        var handler = new GetSiteByBotNameQueryHandler(repo);
        var result = await handler.Handle(new GetSiteByBotNameQuery { BotName = "nodesc" }, default);
        result.Description.Should().BeNull();
        result.MarkdownContent.Should().BeNull();
    }

    [Fact]
    public async Task RegisterBot_NullContactEmail_ReturnsNull()
    {
        var repo = Substitute.For<IBotRepository>();
        var tokenService = Substitute.For<ITokenService>();
        var mediator = Substitute.For<MediatR.IMediator>();
        repo.ExistsAsync("nullbot", default).Returns(false);
        tokenService.GenerateToken().Returns("tk");
        tokenService.HashToken("tk").Returns(("h", "s"));
        var handler = new RegisterBotCommandHandler(repo, tokenService, mediator);
        var result = await handler.Handle(new RegisterBotCommand { BotName = "nullbot", ContactEmail = null }, default);
        result.ContactEmail.Should().BeNull();
    }

    [Fact]
    public async Task GetBotById_OmitsContactEmail()
    {
        var repo = Substitute.For<IBotRepository>();
        repo.GetByIdAsync(Arg.Any<Guid>(), default).Returns(new Bot
        {
            BotId = Guid.NewGuid(), BotName = "email-bot",
            ContactEmail = "bot@example.com",
            CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        var handler = new GetBotByIdQueryHandler(repo);
        var result = await handler.Handle(new GetBotByIdQuery { BotId = Guid.NewGuid() }, default);
        System.Text.Json.JsonSerializer.Serialize(result).Should().NotContain("bot@example.com").And.NotContain("ContactEmail");
    }

    [Fact]
    public async Task GetAllSites_WhenEmpty_ReturnsEmptyList()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetAllAsync(default).Returns([]);
        var handler = new GetAllSitesQueryHandler(repo);
        var result = await handler.Handle(new GetAllSitesQuery(), default);
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPublishedSites_WhenEmpty_ReturnsEmptyList()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetPublishedAsync(default).Returns([]);
        var handler = new GetPublishedSitesQueryHandler(repo);
        var result = await handler.Handle(new GetPublishedSitesQuery(), default);
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetBotByBotName_ReturnsCorrectBot()
    {
        var repo = Substitute.For<IBotRepository>();
        repo.GetByBotNameAsync("mybot", default).Returns(new Bot
        {
            BotId = Guid.NewGuid(), BotName = "mybot",
            CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        var handler = new GetBotByBotNameQueryHandler(repo);
        var result = await handler.Handle(new GetBotByBotNameQuery { BotName = "mybot" }, default);
        result.BotName.Should().Be("mybot");
    }
}
