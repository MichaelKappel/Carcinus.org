using Carcinus.Application.Commands.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class ResetBotTokenExtendedTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ResetBotTokenCommandHandler _sut;

    public ResetBotTokenExtendedTests()
    {
        _sut = new ResetBotTokenCommandHandler(_botRepo, _tokenService, _emailSender, Substitute.For<MediatR.IMediator>());
    }

    [Fact]
    public async Task Handle_UpdatesBotTokenFields()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = "e@e.com", WriteTokenHash = "oh", WriteTokenSalt = "os" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.GenerateToken().Returns("new");
        _tokenService.HashToken("new").Returns(("nh","ns"));

        await _sut.Handle(new ResetBotTokenCommand { BotName = "b", Email = "e@e.com" }, default);

        bot.WriteTokenHash.Should().Be("nh");
        bot.WriteTokenSalt.Should().Be("ns");
        await _botRepo.Received(1).UpdateAsync(bot, default);
    }

    [Fact]
    public async Task Handle_EmailIsTrimmedWhiteSpace_StillValidates()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = "e@e.com", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.GenerateToken().Returns("t");
        _tokenService.HashToken("t").Returns(("h2","s2"));

        var act = () => _sut.Handle(new ResetBotTokenCommand { BotName = "b", Email = "   " }, default);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Handle_SendsEmailAfterTokenUpdate()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = "e@e.com", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.GenerateToken().Returns("new");
        _tokenService.HashToken("new").Returns(("nh","ns"));

        await _sut.Handle(new ResetBotTokenCommand { BotName = "b", Email = "e@e.com" }, default);

        await _emailSender.Received(1).SendWriteTokenAsync("e@e.com", "b", "new", default);
    }

    [Fact]
    public async Task Handle_BotNotFound_Throws()
    {
        _botRepo.GetByBotNameAsync("ghost", default).Returns((Bot?)null);
        var act = () => _sut.Handle(new ResetBotTokenCommand { BotName = "ghost", Email = "e@e.com" }, default);
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}