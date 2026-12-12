using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class DeleteSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private DeleteSiteCommandHandler CreateSut()
        => new(_siteRepo, _botRepo, _tokenService, Substitute.For<IMediator>());

    [Fact]
    public async Task Handle_WhenValidRequest_ShouldDeleteSite()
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
            HtmlTemplate = "<html>{{Content}}</html>"
        };
        var command = new DeleteSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().NotThrowAsync();
        await _siteRepo.Received(1).DeleteAsync(site, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        var siteId = Guid.NewGuid();
        var command = new DeleteSiteCommand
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
            Title = "My Site",
            HtmlTemplate = "<html></html>"
        };
        var command = new DeleteSiteCommand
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
