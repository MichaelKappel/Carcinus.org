using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Queries.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class R41_HandlerBoundaryFinal
{
    readonly IBotRepository _bR=Substitute.For<IBotRepository>();
    readonly ISiteRepository _sR=Substitute.For<ISiteRepository>();
    readonly ITokenService _tS=Substitute.For<ITokenService>();
    readonly IEmailSender _eS=Substitute.For<IEmailSender>();
    readonly ISitePublisher _sP=Substitute.For<ISitePublisher>();
    readonly MediatR.IMediator _m=Substitute.For<MediatR.IMediator>();

    [Fact] public async Task Register_Double_CallsRepositoryTwice() { _bR.ExistsAsync("d",default).Returns(false,false); _tS.GenerateToken().Returns("t1","t2"); _tS.HashToken("t1").Returns(("h1","s1")); _tS.HashToken("t2").Returns(("h2","s2")); var h=new RegisterBotCommandHandler(_bR,_tS,_m); await h.Handle(new RegisterBotCommand{BotName="d"},default); await h.Handle(new RegisterBotCommand{BotName="d2"},default); await _bR.Received(2).ExistsAsync(Arg.Any<string>(),default); }
    
    [Fact] public async Task GetBotByBotName_WithNullEmail_OmitsEmail() { _bR.GetByBotNameAsync("ne",default).Returns(new Bot{BotId=Guid.NewGuid(),BotName="ne",ContactEmail=null,CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}); var h=new GetBotByBotNameQueryHandler(_bR); var r=await h.Handle(new GetBotByBotNameQuery{BotName="ne"},default); System.Text.Json.JsonSerializer.Serialize(r).Should().NotContain("ContactEmail"); }

    [Fact] public async Task CreateSite_NullDescriptionAndMarkdown_ReturnsNulls() { var bot=new Bot{BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="h",WriteTokenSalt="s"}; _bR.GetByBotNameAsync("b",default).Returns(bot); _tS.ValidateToken("t","h","s").Returns(true); var h=new CreateSiteCommandHandler(_sR,_bR,_tS,_m); var r=await h.Handle(new CreateSiteCommand{BotName="b",Title="T",HtmlTemplate="<html></html>",WriteToken="t"},default); r.Description.Should().BeNull(); r.MarkdownContent.Should().BeNull(); }
}