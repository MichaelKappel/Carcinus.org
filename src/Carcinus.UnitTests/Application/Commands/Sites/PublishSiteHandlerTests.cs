using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class PublishSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ISitePublisher _publisher = Substitute.For<ISitePublisher>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private PublishSiteCommandHandler CreateSut()
        => new(_siteRepo, _botRepo, _publisher, _tokenService, Substitute.For<IMediator>());

    [Fact]
    public async Task Handle_WhenValidRequest_ShouldPublishAndReturnPath()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "My Site",
            HtmlTemplate = "<html>{{Content}}</html>",
            IsPublished = false
        };
        var command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token"
        };
        var outputPath = "/published/test-bot/index.html";
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);
        _publisher.PublishAsync(site, "test-bot", Arg.Any<CancellationToken>()).Returns(outputPath);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Should().Be(outputPath);
        site.IsPublished.Should().BeTrue();
        site.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        await _siteRepo.Received(1).UpdateAsync(site, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        var siteId = Guid.NewGuid();
        var command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns((Site?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ShouldThrowKeyNotFoundException()
    {
        var siteId = Guid.NewGuid();
        var site = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        var command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "nonexistent-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("nonexistent-bot", Arg.Any<CancellationToken>()).Returns((Bot?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
    }

    [Fact]
    public async Task Handle_WhenTokenIsInvalid_ShouldThrowUnauthorizedAccessException()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        var command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "invalid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("invalid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(false);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>()
            .WithMessage(ErrorCodes.InvalidWriteToken);
    }
}
