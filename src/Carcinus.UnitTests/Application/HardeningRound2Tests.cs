using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Queries.Bots;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class R2_HandlerNullHardening
{
    readonly IBotRepository bR = Substitute.For<IBotRepository>();
    readonly ISiteRepository sR = Substitute.For<ISiteRepository>();
    readonly ITokenService tS = Substitute.For<ITokenService>();
    readonly IEmailSender eS = Substitute.For<IEmailSender>();
    readonly ISitePublisher sP = Substitute.For<ISitePublisher>();
    readonly MediatR.IMediator m = Substitute.For<MediatR.IMediator>();

    [Fact] public async Task RegisterBot_EmptyName_StillCalled() { bR.ExistsAsync("", default).Returns(false); tS.GenerateToken().Returns("t"); tS.HashToken("t").Returns(("h","s")); var h = new RegisterBotCommandHandler(bR, tS, m); var r = await h.Handle(new RegisterBotCommand { BotName = "" }, default); r.BotName.Should().Be(""); }
    
    [Fact] public async Task ResetToken_BotFound_InvalidChallenge() { var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = "real@t.com", WriteTokenHash = "h", WriteTokenSalt = "s" }; bR.GetByBotNameAsync("b", default).Returns(bot); var h = new ResetBotTokenCommandHandler(bR, tS, new BotResetProofService(TimeProvider.System), m); var a = () => h.Handle(new ResetBotTokenCommand { BotName = "b", Challenge = "wrong" }, default); await a.Should().ThrowAsync<UnauthorizedAccessException>(); }

    [Fact] public async Task Site_Delete_NotFound() { sR.GetByIdAsync(Arg.Any<Guid>(), default).Returns((Site?)null); var h = new DeleteSiteCommandHandler(sR, bR, tS, m); var a = () => h.Handle(new DeleteSiteCommand { SiteId = Guid.NewGuid(), BotName = "x", WriteToken = "t" }, default); await a.Should().ThrowAsync<KeyNotFoundException>(); }

    [Fact] public async Task Site_Publish_NotFound() { sR.GetByIdAsync(Arg.Any<Guid>(), default).Returns((Site?)null); var h = new PublishSiteCommandHandler(sR, bR, sP, tS, m); var a = () => h.Handle(new PublishSiteCommand { SiteId = Guid.NewGuid(), BotName = "x", WriteToken = "t" }, default); await a.Should().ThrowAsync<KeyNotFoundException>(); }

    [Fact] public async Task GetBotById_SiteNotFound() { bR.GetByIdAsync(Arg.Any<Guid>(), default).Returns((Bot?)null); var h = new GetBotByIdQueryHandler(bR); var a = () => h.Handle(new GetBotByIdQuery { BotId = Guid.NewGuid() }, default); await a.Should().ThrowAsync<KeyNotFoundException>(); }

    [Fact] public async Task GetSiteByBotName_SiteNotFound() { sR.GetByBotNameAsync(Arg.Any<string>(), default).Returns((Site?)null); var h = new GetSiteByBotNameQueryHandler(sR); var a = () => h.Handle(new GetSiteByBotNameQuery { BotName = "x" }, default); await a.Should().ThrowAsync<KeyNotFoundException>(); }
}