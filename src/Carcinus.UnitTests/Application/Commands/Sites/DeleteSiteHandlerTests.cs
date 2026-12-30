using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using Carcinus.Application.Messaging;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class DeleteSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private DeleteSiteCommandHandler CreateSut()
        => new(_siteRepo, _botRepo, _tokenService);

    [Fact]
    public async Task Handle_WhenValidRequest_ShouldDeleteSite()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "My Site",
            HtmlTemplate = "<html>{{Content}}</html>"
        };
        DeleteSiteCommand command = new DeleteSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        DeleteSiteCommandHandler sut = CreateSut();
        Func<Task<bool>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().NotThrowAsync();
        await _siteRepo.Received(1).DeleteAsync(site, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        Guid siteId = Guid.NewGuid();
        DeleteSiteCommand command = new DeleteSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns((Site?)null);

        DeleteSiteCommandHandler sut = CreateSut();
        Func<Task<bool>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }

    [Fact]
    public async Task Handle_WhenTokenIsInvalid_ShouldThrowUnauthorizedAccessException()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "My Site",
            HtmlTemplate = "<html></html>"
        };
        DeleteSiteCommand command = new DeleteSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "invalid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("invalid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(false);

        DeleteSiteCommandHandler sut = CreateSut();
        Func<Task<bool>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedException>()
            .WithMessage(ErrorCodes.InvalidWriteToken);
    }
}
