using Carcinus.Application.Queries.Sites;
using Carcinus.Application.Queries.Bots;
using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class R32_QueryHardeningMax
{
    [Fact] public async Task GetSiteById_ReturnsCorrectUpdatedUtc() { var repo=Substitute.For<ISiteRepository>(); var d=DateTime.UtcNow; repo.GetByIdAsync(Arg.Any<Guid>(),default).Returns(new Site{SiteId=Guid.NewGuid(),Title="T",HtmlTemplate="<></>",UpdatedUtc=d,CreatedUtc=d}); var h=new GetSiteByIdQueryHandler(repo); var r=await h.Handle(new GetSiteByIdQuery{SiteId=Guid.NewGuid()},default); r.UpdatedUtc.Should().BeCloseTo(d,TimeSpan.FromSeconds(1)); }
    [Fact] public async Task GetSiteByBotName_ReturnsCorrectCreatedUtc() { var repo=Substitute.For<ISiteRepository>(); var d=DateTime.UtcNow; repo.GetByBotNameAsync("b",default).Returns(new Site{SiteId=Guid.NewGuid(),Title="T",HtmlTemplate="<></>",CreatedUtc=d,UpdatedUtc=d}); var h=new GetSiteByBotNameQueryHandler(repo); var r=await h.Handle(new GetSiteByBotNameQuery{BotName="b"},default); r.CreatedUtc.Should().BeCloseTo(d,TimeSpan.FromSeconds(1)); }
    [Fact] public async Task GetBotById_ReturnsCorrectUpdatedUtc() { var repo=Substitute.For<IBotRepository>(); var d=DateTime.UtcNow; repo.GetByIdAsync(Arg.Any<Guid>(),default).Returns(new Bot{BotId=Guid.NewGuid(),BotName="b",CreatedUtc=d,UpdatedUtc=d}); var h=new GetBotByIdQueryHandler(repo); var r=await h.Handle(new GetBotByIdQuery{BotId=Guid.NewGuid()},default); r.UpdatedUtc.Should().BeCloseTo(d,TimeSpan.FromSeconds(1)); }
    [Fact] public async Task GetLlmstxtFull_WithMultipleSites_IsMarkdown() { var repo=Substitute.For<ISiteRepository>(); repo.GetPublishedAsync(default).Returns([new Site{SiteId=Guid.NewGuid(),Title="Alpha",IsPublished=true,UpdatedUtc=DateTime.UtcNow,CreatedUtc=DateTime.UtcNow},new Site{SiteId=Guid.NewGuid(),Title="Beta",IsPublished=true,UpdatedUtc=DateTime.UtcNow,CreatedUtc=DateTime.UtcNow}]); var h=new GetLlmstxtFullQueryHandler(Carcinus.UnitTests.Application.Queries.Content.PublicTextTestFixture.FromSites(repo)); var r=await h.Handle(new GetLlmstxtFullQuery(),default); r.ContentType.Should().Be("text/markdown"); r.Content.Should().Contain("Alpha").And.Contain("Beta"); }
}