using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Sites;

public sealed class GetSiteByBotNameHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetSiteByBotNameQueryHandler CreateSut()
        => new(_siteRepo);

    [Fact]
    public async Task Handle_WhenSiteExists_ShouldReturnSiteDto()
    {
        var siteId = Guid.NewGuid();
        var botId = Guid.NewGuid();
        var createdUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var updatedUtc = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var site = new Site
        {
            SiteId = siteId,
            BotId = botId,
            Title = "My Bot Site",
            Description = "Bot description",
            HtmlTemplate = "<html>{{Content}}</html>",
            MarkdownContent = "# Bot Page",
            IsPublished = true,
            Version = 2,
            CreatedUtc = createdUtc,
            UpdatedUtc = updatedUtc
        };
        var query = new GetSiteByBotNameQuery { BotName = "my-bot" };
        _siteRepo.GetByBotNameAsync("my-bot", Arg.Any<CancellationToken>()).Returns(site);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.SiteId.Should().Be(siteId);
        result.BotId.Should().Be(botId);
        result.Title.Should().Be("My Bot Site");
        result.Description.Should().Be("Bot description");
        result.MarkdownContent.Should().Be("# Bot Page");
        result.IsPublished.Should().BeTrue();
        result.Version.Should().Be(2);
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        var query = new GetSiteByBotNameQuery { BotName = "unknown-bot" };
        _siteRepo.GetByBotNameAsync("unknown-bot", Arg.Any<CancellationToken>())
            .Returns((Site?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }
}
