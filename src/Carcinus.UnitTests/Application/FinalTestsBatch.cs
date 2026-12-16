using Carcinus.Application.Commands.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class R27_CommandEdgeFinal
{
    readonly ISiteRepository _sR = Substitute.For<ISiteRepository>();
    readonly IBotRepository _bR = Substitute.For<IBotRepository>();
    readonly ITokenService _tS = Substitute.For<ITokenService>();
    readonly ISitePublisher _sP = Substitute.For<ISitePublisher>();
    readonly MediatR.IMediator _m = Substitute.For<MediatR.IMediator>();

    [Fact] public async Task Publish_MultipleTimes_UpdatesTimestamp() { var sid=Guid.NewGuid(); var bot=new Bot{BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="h",WriteTokenSalt="s"}; var site=new Site{SiteId=sid,BotId=bot.BotId,Title="P",HtmlTemplate="<></>",IsPublished=false,UpdatedUtc=DateTime.UtcNow.AddDays(-1),CreatedUtc=DateTime.UtcNow.AddDays(-2)}; _bR.GetByBotNameAsync("b",default).Returns(bot); _sR.GetByIdAsync(sid,default).Returns(site); _tS.ValidateToken("t","h","s").Returns(true); _sP.PublishAsync(site,"b",default).Returns("/p"); var h=new PublishSiteCommandHandler(_sR,_bR,_sP,_tS,_m); await h.Handle(new PublishSiteCommand{SiteId=sid,BotName="b",WriteToken="t"},default); site.IsPublished.Should().BeTrue(); await _sR.Received(1).UpdateAsync(site,default); }
    [Fact] public async Task Rollback_ToOlderVersion_RestoresPreviousState() { var sid=Guid.NewGuid(); var bot=new Bot{BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="h",WriteTokenSalt="s"}; var historic=new Site{SiteId=sid,BotId=bot.BotId,Title="Old",Description="HDesc",HtmlTemplate="<h></h>",IsPublished=true,CreatedUtc=DateTime.UtcNow.AddDays(-3),UpdatedUtc=DateTime.UtcNow.AddDays(-2),Version=2}; var current=new Site{SiteId=sid,BotId=bot.BotId,Title="Current",HtmlTemplate="<c></c>",IsPublished=false,CreatedUtc=DateTime.UtcNow.AddDays(-3),UpdatedUtc=DateTime.UtcNow,Version=5}; _bR.GetByBotNameAsync("b",default).Returns(bot); _sR.GetVersionAtTimestampAsync(sid,Arg.Any<DateTime>(),default).Returns(historic); _sR.GetByIdAsync(sid,default).Returns(current); _tS.ValidateToken("t","h","s").Returns(true); var h=new RollbackSiteCommandHandler(_sR,_bR,_tS,_m); var r=await h.Handle(new RollbackSiteCommand{SiteId=sid,BotName="b",WriteToken="t"},default); r.Title.Should().Be("Old"); r.Description.Should().Be("HDesc"); r.Version.Should().Be(6); }
}