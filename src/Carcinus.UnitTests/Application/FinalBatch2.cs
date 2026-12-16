using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class HB2_CommandEdgeFinal
{
    readonly ISiteRepository _sR = Substitute.For<ISiteRepository>();
    readonly IBotRepository _bR = Substitute.For<IBotRepository>();
    readonly ITokenService _tS = Substitute.For<ITokenService>();
    readonly MediatR.IMediator _m = Substitute.For<MediatR.IMediator>();

    [Fact] public async Task UpdateSite_OnlyDescriptionChanged_TitleUnchanged() { var sid=Guid.NewGuid(); var bot=new Bot{BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="h",WriteTokenSalt="s"}; var site=new Site{SiteId=sid,BotId=bot.BotId,Title="OriginalTitle",Description="Old",HtmlTemplate="<></>",Version=3,CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}; _bR.GetByBotNameAsync("b",default).Returns(bot); _sR.GetByIdAsync(sid,default).Returns(site); _tS.ValidateToken("t","h","s").Returns(true); var h=new UpdateSiteCommandHandler(_sR,_bR,_tS,_m); var r=await h.Handle(new UpdateSiteCommand{SiteId=sid,BotName="b",WriteToken="t",Description="NewDesc"},default); r.Title.Should().Be("OriginalTitle"); r.Description.Should().Be("NewDesc"); r.Version.Should().Be(4); }
    [Fact] public async Task CreateSite_OnlyRequiredFields_Works() { var bot=new Bot{BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="h",WriteTokenSalt="s"}; _bR.GetByBotNameAsync("b",default).Returns(bot); _tS.ValidateToken("t","h","s").Returns(true); var h=new CreateSiteCommandHandler(_sR,_bR,_tS,_m); var r=await h.Handle(new CreateSiteCommand{BotName="b",Title="T",HtmlTemplate="<html></html>",WriteToken="t"},default); r.Description.Should().BeNull(); r.MarkdownContent.Should().BeNull(); }
}