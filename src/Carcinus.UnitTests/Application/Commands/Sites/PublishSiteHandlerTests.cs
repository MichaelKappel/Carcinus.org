using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Application.PublicRead;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class PublishSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private PublishSiteCommandHandler CreateSut()
        => new(_siteRepo, _botRepo, _tokenService, new PublicReadOrigin(new Uri("https://carcinus.org")));

    [Fact]
    public async Task A_draft_becomes_public_and_the_answer_is_its_address()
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
            HtmlTemplate = "<html>{{Content}}</html>",
            IsPublished = false
        };
        PublishSiteCommand command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        PublishSiteCommandHandler sut = CreateSut();
        string result = await sut.Handle(command, CancellationToken.None);

        result.Should().Be("https://carcinus.org/public/test-bot/");
        site.IsPublished.Should().BeTrue();
        site.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        await _siteRepo.Received(1).UpdateAsync(site, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        Guid siteId = Guid.NewGuid();
        PublishSiteCommand command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns((Site?)null);

        PublishSiteCommandHandler sut = CreateSut();
        Func<Task<string>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ShouldThrowKeyNotFoundException()
    {
        Guid siteId = Guid.NewGuid();
        Site site = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        PublishSiteCommand command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "nonexistent-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("nonexistent-bot", Arg.Any<CancellationToken>()).Returns((Bot?)null);

        PublishSiteCommandHandler sut = CreateSut();
        Func<Task<string>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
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
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        PublishSiteCommand command = new PublishSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "invalid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("invalid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(false);

        PublishSiteCommandHandler sut = CreateSut();
        Func<Task<string>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedException>()
            .WithMessage(ErrorCodes.InvalidWriteToken);
    }
}
