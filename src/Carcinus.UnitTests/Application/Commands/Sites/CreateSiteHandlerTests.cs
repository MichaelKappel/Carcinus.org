using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class CreateSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private CreateSiteCommandHandler CreateSut()
        => new(_siteRepo, _botRepo, _tokenService, Substitute.For<IMediator>());

    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateSiteAndReturnDto()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var command = new CreateSiteCommand
        {
            BotName = "test-bot",
            Title = "My Site",
            Description = "A test site",
            HtmlTemplate = "<html>{{Content}}</html>",
            MarkdownContent = "# Hello",
            WriteToken = "valid-token"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken(command.WriteToken, bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.SiteId.Should().NotBeEmpty();
        result.BotId.Should().Be(bot.BotId);
        result.Title.Should().Be("My Site");
        result.Description.Should().Be("A test site");
        result.HtmlTemplate.Should().Be("<html>{{Content}}</html>");
        result.MarkdownContent.Should().Be("# Hello");
        result.IsPublished.Should().BeFalse();
        result.Version.Should().Be(1);
        result.CreatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        result.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        await _siteRepo.Received(1).AddAsync(Arg.Any<Site>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ShouldThrowKeyNotFoundException()
    {
        var command = new CreateSiteCommand
        {
            BotName = "nonexistent-bot",
            Title = "My Site",
            HtmlTemplate = "<html>{{Content}}</html>",
            WriteToken = "token"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>())
            .Returns((Bot?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
    }

    [Fact]
    public async Task Handle_WhenTokenIsInvalid_ShouldThrowUnauthorizedAccessException()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var command = new CreateSiteCommand
        {
            BotName = "test-bot",
            Title = "My Site",
            HtmlTemplate = "<html>{{Content}}</html>",
            WriteToken = "invalid-token"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken(command.WriteToken, bot.WriteTokenHash, bot.WriteTokenSalt).Returns(false);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>()
            .WithMessage(ErrorCodes.InvalidWriteToken);
    }

    [Fact]
    public async Task Handle_WhenDescriptionAndMarkdownAreNull_ShouldSucceed()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var command = new CreateSiteCommand
        {
            BotName = "test-bot",
            Title = "My Site",
            Description = null,
            HtmlTemplate = "<html>{{Content}}</html>",
            MarkdownContent = null,
            WriteToken = "valid-token"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken(command.WriteToken, bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Description.Should().BeNull();
        result.MarkdownContent.Should().BeNull();
    }

    [Fact]
    public async Task Handle_WhenCreated_ShouldHaveDefaultValues()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var command = new CreateSiteCommand
        {
            BotName = "test-bot",
            Title = "My Site",
            HtmlTemplate = "<html>{{Content}}</html>",
            WriteToken = "valid-token"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken(command.WriteToken, bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.IsPublished.Should().BeFalse();
        result.Version.Should().Be(1);
    }
}
