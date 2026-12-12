using Carcinus.Application.Queries.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Sites;

public sealed class SiteQueryExtendedTests
{
    [Fact]
    public async Task GetSiteById_WhenFound_ReturnsCorrectVersion()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetByIdAsync(Arg.Any<Guid>(), default).Returns(new Site { SiteId = Guid.NewGuid(), Title = "T", HtmlTemplate = "<></>", Version = 7, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow });
        var h = new GetSiteByIdQueryHandler(repo);
        var r = await h.Handle(new GetSiteByIdQuery { SiteId = Guid.NewGuid() }, default);
        r.Version.Should().Be(7);
    }

    [Fact]
    public async Task GetAllSites_WhenEmpty_ReturnsEmpty()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetAllAsync(default).Returns([]);
        var h = new GetAllSitesQueryHandler(repo);
        var r = await h.Handle(new GetAllSitesQuery(), default);
        r.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPublishedSites_ReturnsIsPublishedTrue()
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetPublishedAsync(default).Returns([new Site { SiteId = Guid.NewGuid(), Title = "P", IsPublished = true, HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }]);
        var h = new GetPublishedSitesQueryHandler(repo);
        var r = await h.Handle(new GetPublishedSitesQuery(), default);
        r.Should().ContainSingle().Which.IsPublished.Should().BeTrue();
    }

    [Fact]
    public async Task GetSiteByBotName_ReturnsSiteId()
    {
        var sid = Guid.NewGuid();
        var repo = Substitute.For<ISiteRepository>();
        repo.GetByBotNameAsync("test", default).Returns(new Site { SiteId = sid, Title = "T", HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow });
        var h = new GetSiteByBotNameQueryHandler(repo);
        var r = await h.Handle(new GetSiteByBotNameQuery { BotName = "test" }, default);
        r.SiteId.Should().Be(sid);
    }
}