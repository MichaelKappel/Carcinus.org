using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class R37_HandlerEdgeFinal
{
    readonly IBotRepository _bR=Substitute.For<IBotRepository>();
    readonly ISiteRepository _sR=Substitute.For<ISiteRepository>();
    readonly ITokenService _tS=Substitute.For<ITokenService>();
    readonly IEmailSender _eS=Substitute.For<IEmailSender>();
    readonly ISitePublisher _sP=Substitute.For<ISitePublisher>();
    readonly MediatR.IMediator _m=Substitute.For<MediatR.IMediator>();

    [Fact] public async Task RegisterBot_EmptyEmail_Accepted() { _bR.ExistsAsync("b",default).Returns(false); _tS.GenerateToken().Returns("t"); _tS.HashToken("t").Returns(("h","s")); var h=new RegisterBotCommandHandler(_bR,_tS,_m); var r=await h.Handle(new RegisterBotCommand{BotName="b",ContactEmail=""},default); r.BotName.Should().Be("b"); }

    [Fact] public async Task ResetToken_NullChallenge_Throws() { var bot=new Bot{BotId=Guid.NewGuid(),BotName="b",ContactEmail="e@e.com",WriteTokenHash="h",WriteTokenSalt="s"}; _bR.GetByBotNameAsync("b",default).Returns(bot); var h=new ResetBotTokenCommandHandler(_bR,_tS,new BotResetProofService(TimeProvider.System),_m); var a=()=>h.Handle(new ResetBotTokenCommand{BotName="b",Challenge=null!},default); await a.Should().ThrowAsync<UnauthorizedAccessException>(); }

    [Fact] public async Task DeleteSite_InvalidToken_Throws() { var sid=Guid.NewGuid(); var bot=new Bot{BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="h",WriteTokenSalt="s"}; var site=new Site{SiteId=sid,Title="D",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}; _sR.GetByIdAsync(sid,default).Returns(site); _bR.GetByBotNameAsync("b",default).Returns(bot); _tS.ValidateToken("wrong","h","s").Returns(false); var h=new DeleteSiteCommandHandler(_sR,_bR,_tS,_m); var a=()=>h.Handle(new DeleteSiteCommand{SiteId=sid,BotName="b",WriteToken="wrong"},default); await a.Should().ThrowAsync<UnauthorizedAccessException>(); }

    [Fact] public async Task PublishSite_BotNotFound_Throws() { var sid=Guid.NewGuid(); var site=new Site{SiteId=sid,HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}; _sR.GetByIdAsync(sid,default).Returns(site); _bR.GetByBotNameAsync("ghost",default).Returns((Bot?)null); var h=new PublishSiteCommandHandler(_sR,_bR,_sP,_tS,_m); var a=()=>h.Handle(new PublishSiteCommand{SiteId=sid,BotName="ghost",WriteToken="t"},default); await a.Should().ThrowAsync<KeyNotFoundException>(); }
}