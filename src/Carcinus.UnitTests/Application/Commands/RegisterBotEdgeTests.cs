using Carcinus.Application.Commands.Bots;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class RegisterBotEdgeTests
{
    [Fact]
    public async Task Handle_ContactEmailEmptyString_StoredAsEmpty()
    {
        var repo = Substitute.For<IBotRepository>();
        var token = Substitute.For<ITokenService>();
        repo.ExistsAsync("b", default).Returns(false);
        token.GenerateToken().Returns("t");
        token.HashToken("t").Returns(("h","s"));
        var handler = new RegisterBotCommandHandler(repo, token, Substitute.For<MediatR.IMediator>());
        var r = await handler.Handle(new RegisterBotCommand { BotName = "b", ContactEmail = "" }, default);
        r.ContactEmail.Should().Be("");
    }

    [Fact]
    public async Task Handle_VeryLongBotName_Works()
    {
        var repo = Substitute.For<IBotRepository>();
        var token = Substitute.For<ITokenService>();
        var longName = new string('a', 60);
        repo.ExistsAsync(longName, default).Returns(false);
        token.GenerateToken().Returns("t");
        token.HashToken("t").Returns(("h","s"));
        var handler = new RegisterBotCommandHandler(repo, token, Substitute.For<MediatR.IMediator>());
        var r = await handler.Handle(new RegisterBotCommand { BotName = longName }, default);
        r.BotName.Should().Be(longName);
    }

    [Fact]
    public async Task Handle_GeneratesDifferentTokens()
    {
        var repo = Substitute.For<IBotRepository>();
        var token = Substitute.For<ITokenService>();
        repo.ExistsAsync(Arg.Any<string>(), default).Returns(false);
        token.GenerateToken().Returns("t1", "t2");
        token.HashToken("t1").Returns(("h1","s1"));
        token.HashToken("t2").Returns(("h2","s2"));
        var handler = new RegisterBotCommandHandler(repo, token, Substitute.For<MediatR.IMediator>());
        var r1 = await handler.Handle(new RegisterBotCommand { BotName = "a" }, default);
        var r2 = await handler.Handle(new RegisterBotCommand { BotName = "b" }, default);
        r1.WriteToken.Should().NotBe(r2.WriteToken);
    }
}