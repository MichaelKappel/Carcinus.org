using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Queries.Sites;
using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application;

public sealed class P1_HandlerComposition
{
    readonly IBotRepository _bR=Substitute.For<IBotRepository>();
    readonly ISiteRepository _sR=Substitute.For<ISiteRepository>();
    readonly ITokenService _tS=Substitute.For<ITokenService>();
    readonly ISitePublisher _sP=Substitute.For<ISitePublisher>();
    readonly MediatR.IMediator _m=Substitute.For<MediatR.IMediator>();

    [Fact] public async Task RegisterBot_CallsExistsOnce() { _bR.ExistsAsync("c",default).Returns(false); _tS.GenerateToken().Returns("t"); _tS.HashToken("t").Returns(("h","s")); var h=new RegisterBotCommandHandler(_bR,_tS,_m); await h.Handle(new RegisterBotCommand{BotName="c"},default); await _bR.Received(1).ExistsAsync("c",default); }
    [Fact] public async Task CreateSite_BotNotFound_Throws() { _bR.GetByBotNameAsync("x",default).Returns((Bot?)null); var h=new CreateSiteCommandHandler(_sR,_bR,_tS,_m); var a=()=>h.Handle(new CreateSiteCommand{BotName="x",Title="T",HtmlTemplate="<html></html>",WriteToken="t"},default); await a.Should().ThrowAsync<KeyNotFoundException>(); }
    [Fact] public async Task DeleteSite_SiteNotFound_Throws() { _sR.GetByIdAsync(Arg.Any<Guid>(),default).Returns((Site?)null); var h=new DeleteSiteCommandHandler(_sR,_bR,_tS,_m); var a=()=>h.Handle(new DeleteSiteCommand{SiteId=Guid.NewGuid(),BotName="x",WriteToken="t"},default); await a.Should().ThrowAsync<KeyNotFoundException>(); }
    [Fact] public async Task GetSiteById_NullSite_Throws() { _sR.GetByIdAsync(Arg.Any<Guid>(),default).Returns((Site?)null); var h=new GetSiteByIdQueryHandler(_sR); var a=()=>h.Handle(new GetSiteByIdQuery{SiteId=Guid.NewGuid()},default); await a.Should().ThrowAsync<KeyNotFoundException>(); }
    [Fact] public async Task GetSitePreview_NullSite_Throws() { _sR.GetByIdAsync(Arg.Any<Guid>(),default).Returns((Site?)null); var h=new GetSitePreviewQueryHandler(_sR); var a=()=>h.Handle(new GetSitePreviewQuery{SiteId=Guid.NewGuid()},default); await a.Should().ThrowAsync<KeyNotFoundException>(); }
}