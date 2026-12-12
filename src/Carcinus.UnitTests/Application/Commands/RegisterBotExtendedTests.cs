using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class RegisterBotExtendedTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly RegisterBotCommandHandler _sut;

    public RegisterBotExtendedTests()
    {
        _sut = new RegisterBotCommandHandler(_botRepo, _tokenService, Substitute.For<MediatR.IMediator>());
    }

    [Fact]
    public async Task Handle_GeneratesUniqueBotIds()
    {
        _botRepo.ExistsAsync(Arg.Any<string>(), default).Returns(false);
        _tokenService.GenerateToken().Returns("t");
        _tokenService.HashToken("t").Returns(("h","s"));

        var r1 = await _sut.Handle(new RegisterBotCommand { BotName = "a" }, default);
        var r2 = await _sut.Handle(new RegisterBotCommand { BotName = "b" }, default);

        r1.BotId.Should().NotBe(r2.BotId);
    }

    [Fact]
    public async Task Handle_CallsExistsAsync()
    {
        _botRepo.ExistsAsync("check", default).Returns(false);
        _tokenService.GenerateToken().Returns("t");
        _tokenService.HashToken("t").Returns(("h","s"));

        await _sut.Handle(new RegisterBotCommand { BotName = "check" }, default);

        await _botRepo.Received(1).ExistsAsync("check", default);
    }

    [Fact]
    public async Task Handle_EmptyEmail_Works()
    {
        _botRepo.ExistsAsync("noemail", default).Returns(false);
        _tokenService.GenerateToken().Returns("t");
        _tokenService.HashToken("t").Returns(("h","s"));

        var r = await _sut.Handle(new RegisterBotCommand { BotName = "noemail", ContactEmail = "" }, default);

        r.ContactEmail.Should().Be("");
    }

    [Fact]
    public async Task Handle_TokenGenerationCalled()
    {
        _botRepo.ExistsAsync("gen", default).Returns(false);
        _tokenService.GenerateToken().Returns("raw");
        _tokenService.HashToken("raw").Returns(("hash","salt"));

        await _sut.Handle(new RegisterBotCommand { BotName = "gen" }, default);

        _tokenService.Received(1).GenerateToken();
        _tokenService.Received(1).HashToken("raw");
    }
}