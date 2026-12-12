using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class ResetBotTokenHandlerTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();

    private ResetBotTokenCommandHandler CreateSut()
        => new(_botRepo, _tokenService, _emailSender, Substitute.For<IMediator>());

    [Fact]
    public async Task Handle_WhenValidRequest_ShouldResetTokenAndReturnNewToken()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "old-hash",
            WriteTokenSalt = "old-salt",
            ContactEmail = "test@example.com"
        };
        var command = new ResetBotTokenCommand
        {
            BotName = "test-bot",
            Email = "test@example.com"
        };
        var rawToken = "new-token-456";
        var hash = "new-hash";
        var salt = "new-salt";
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Should().Be(rawToken);
        bot.WriteTokenHash.Should().Be(hash);
        bot.WriteTokenSalt.Should().Be(salt);
        bot.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        await _botRepo.Received(1).UpdateAsync(bot, Arg.Any<CancellationToken>());
        await _emailSender.Received(1).SendWriteTokenAsync(
            "test@example.com", "test-bot", rawToken, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ShouldThrowKeyNotFoundException()
    {
        var command = new ResetBotTokenCommand
        {
            BotName = "nonexistent-bot",
            Email = "test@example.com"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>())
            .Returns((Bot?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
    }

    [Fact]
    public async Task Handle_WhenEmailIsEmpty_ShouldThrowArgumentException()
    {
        var command = new ResetBotTokenCommand
        {
            BotName = "test-bot",
            Email = ""
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>())
            .Returns(new Bot { BotName = "test-bot", ContactEmail = "test@example.com" });

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("Email is required.*");
    }

    [Fact]
    public async Task Handle_WhenEmailIsWhitespace_ShouldThrowArgumentException()
    {
        var command = new ResetBotTokenCommand
        {
            BotName = "test-bot",
            Email = "   "
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>())
            .Returns(new Bot { BotName = "test-bot", ContactEmail = "test@example.com" });

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("Email is required.*");
    }

    [Fact]
    public async Task Handle_WhenEmailDoesNotMatch_ShouldThrowUnauthorizedAccessException()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            ContactEmail = "registered@example.com"
        };
        var command = new ResetBotTokenCommand
        {
            BotName = "test-bot",
            Email = "wrong@example.com"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Handle_WhenBotHasNoContactEmail_ShouldThrowUnauthorizedAccessException()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            ContactEmail = null
        };
        var command = new ResetBotTokenCommand
        {
            BotName = "test-bot",
            Email = "test@example.com"
        };
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Handle_WhenEmailCaseDiffers_ShouldSucceed()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "old-hash",
            WriteTokenSalt = "old-salt",
            ContactEmail = "Test@Example.com"
        };
        var command = new ResetBotTokenCommand
        {
            BotName = "test-bot",
            Email = "test@example.com"
        };
        var rawToken = "new-token-789";
        var hash = "new-hash";
        var salt = "new-salt";
        _botRepo.GetByBotNameAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Should().Be(rawToken);
    }
}
