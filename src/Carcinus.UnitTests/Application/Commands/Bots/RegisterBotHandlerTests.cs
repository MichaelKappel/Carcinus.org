using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using Carcinus.Application.Messaging;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class RegisterBotHandlerTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private RegisterBotCommandHandler CreateSut()
        => new(_botRepo, _tokenService);

    [Fact]
    public async Task Handle_WhenBotDoesNotExist_ShouldCreateBotAndReturnResponse()
    {
        RegisterBotCommand command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = "test@example.com"
        };
        string rawToken = "generated-token-123";
        string hash = "hashed-token";
        string salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        RegisterBotCommandHandler sut = CreateSut();
        BotRegistrationResponse result = await sut.Handle(command, CancellationToken.None);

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
        RegisterBotCommand command = new RegisterBotCommand
        {
            BotName = "existing-bot",
            ContactEmail = "test@example.com"
        };
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(true);

        RegisterBotCommandHandler sut = CreateSut();
        Func<Task<BotRegistrationResponse>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage(ErrorCodes.BotAlreadyExists);
    }

    [Fact]
    public async Task Handle_WhenContactEmailIsNull_ShouldCreateBotWithNullEmail()
    {
        RegisterBotCommand command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = null
        };
        string rawToken = "generated-token-123";
        string hash = "hashed-token";
        string salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        RegisterBotCommandHandler sut = CreateSut();
        BotRegistrationResponse result = await sut.Handle(command, CancellationToken.None);

        result.ContactEmail.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldCallGenerateTokenAndHashToken()
    {
        RegisterBotCommand command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = "test@example.com"
        };
        string rawToken = "generated-token-123";
        string hash = "hashed-token";
        string salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        RegisterBotCommandHandler sut = CreateSut();
        await sut.Handle(command, CancellationToken.None);

        _tokenService.Received(1).GenerateToken();
        _tokenService.Received(1).HashToken(rawToken);
    }

    [Fact]
    public async Task Handle_ShouldAddBotToRepository()
    {
        RegisterBotCommand command = new RegisterBotCommand
        {
            BotName = "test-bot",
            ContactEmail = "test@example.com"
        };
        string rawToken = "generated-token-123";
        string hash = "hashed-token";
        string salt = "salt-value";
        _botRepo.ExistsAsync(command.BotName, Arg.Any<CancellationToken>()).Returns(false);
        _tokenService.GenerateToken().Returns(rawToken);
        _tokenService.HashToken(rawToken).Returns((hash, salt));

        RegisterBotCommandHandler sut = CreateSut();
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
