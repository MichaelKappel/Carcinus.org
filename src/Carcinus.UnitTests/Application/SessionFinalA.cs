using Carcinus.Application.Queries.Sites;
using Carcinus.Application.Queries.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class SF1_QueryFinalHardening
{
    [Fact] public async Task GetAllSites_OneSite_ReturnsCorrectSiteId() { var r=Substitute.For<ISiteRepository>(); var sid=Guid.NewGuid(); r.GetAllAsync(default).Returns([new Site{SiteId=sid,Title="X",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}]); var h=new GetAllSitesQueryHandler(r); var result=await h.Handle(new GetAllSitesQuery(),default); result[0].SiteId.Should().Be(sid); }
    [Fact] public async Task GetPublishedSites_OneSite_ReturnsOne() { var r=Substitute.For<ISiteRepository>(); r.GetPublishedAsync(default).Returns([new Site{SiteId=Guid.NewGuid(),Title="P",IsPublished=true,HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}]); var h=new GetPublishedSitesQueryHandler(r); var result=await h.Handle(new GetPublishedSitesQuery(),default); result.Should().HaveCount(1); result[0].IsPublished.Should().BeTrue(); }
    [Fact] public async Task GetSiteById_ReturnsCorrectBotId() { var r=Substitute.For<ISiteRepository>(); var bid=Guid.NewGuid(); r.GetByIdAsync(Arg.Any<Guid>(),default).Returns(new Site{SiteId=Guid.NewGuid(),BotId=bid,Title="T",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}); var h=new GetSiteByIdQueryHandler(r); var result=await h.Handle(new GetSiteByIdQuery{SiteId=Guid.NewGuid()},default); result.BotId.Should().Be(bid); }
    [Fact] public async Task GetBotById_ReturnsCorrectBotName() { var r=Substitute.For<IBotRepository>(); r.GetByIdAsync(Arg.Any<Guid>(),default).Returns(new Bot{BotId=Guid.NewGuid(),BotName="TargetBot",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}); var h=new GetBotByIdQueryHandler(r); var result=await h.Handle(new GetBotByIdQuery{BotId=Guid.NewGuid()},default); result.BotName.Should().Be("TargetBot"); }
    [Fact] public async Task CheckAvailability_ReturnsCorrectBotName() { var r=Substitute.For<IBotRepository>(); r.ExistsAsync("checkme",default).Returns(false); var h=new CheckBotAvailabilityQueryHandler(r); var result=await h.Handle(new CheckBotAvailabilityQuery{BotName="checkme"},default); result.Available.Should().BeTrue(); }
}