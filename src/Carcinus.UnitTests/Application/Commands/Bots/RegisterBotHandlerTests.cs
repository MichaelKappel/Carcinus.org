using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class RegisterBotHandlerTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private RegisterBotCommandHandler CreateSut()
        => new(_botRepo, _tokenService, Substitute.For<IMediator>());

    [Fact]
    public async Task Handle_WhenBotDoesNotExist_ShouldCreateBotAndReturnResponse()
    {
        var command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = "test@example.com"
        };
        var rawToken = "generated-token-123";
        var hash = "hashed-token";
        var salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.BotId.Should().NotBeEmpty();
        result.BotName.Should().Be("test-bot");
        result.WriteToken.Should().Be(rawToken);
        result.ContactEmail.Should().Be("test@example.com");
        result.CreatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        result.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Handle_WhenBotAlreadyExists_ShouldThrowInvalidOperationException()
    {
        var command = new RegisterBotCommand
        {
            BotName = "existing-bot",
            ContactEmail = "test@example.com"
        };
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(true);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage(ErrorCodes.BotAlreadyExists);
    }

    [Fact]
    public async Task Handle_WhenContactEmailIsNull_ShouldCreateBotWithNullEmail()
    {
        var command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = null
        };
        var rawToken = "generated-token-123";
        var hash = "hashed-token";
        var salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.ContactEmail.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldCallGenerateTokenAndHashToken()
    {
        var command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = "test@example.com"
        };
        var rawToken = "generated-token-123";
        var hash = "hashed-token";
        var salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        var sut = CreateSut();
        await sut.Handle(command, CancellationToken.None);

        _tokenService.Received(1).GenerateToken();
        _tokenService.Received(1).HashToken(rawToken);
    }

    [Fact]
    public async Task Handle_ShouldAddBotToRepository()
    {
        var command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = "test@example.com"
        };
        var rawToken = "generated-token-123";
        var hash = "hashed-token";
        var salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        var sut = CreateSut();
        await sut.Handle(command, CancellationToken.None);

        await _botRepo.Received(1).AddAsync(
            Arg.Is<Bot>(b =>
                b.BotName == "test-bot" &&
                b.WriteTokenHash == hash &&
                b.WriteTokenSalt == salt &&
                b.ContactEmail == "test@example.com"),
            Arg.Any<CancellationToken>());
    }
}
