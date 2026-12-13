using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Content;

public sealed class GetSitesMarkdownHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetSitesMarkdownQueryHandler CreateSut()
        => new(PublicTextTestFixture.FromSites(_siteRepo));

    [Fact]
    public async Task Handle_WhenSitesExist_ShouldReturnMarkdownTable()
    {
        var site1 = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Alpha Site",
            Description = "First site",
            IsPublished = true
        };
        var site2 = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Beta Site",
            Description = null,
            IsPublished = true
        };
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Site> { site1, site2 });

        var sut = CreateSut();
        var result = await sut.Handle(new GetSitesMarkdownQuery(), CancellationToken.None);

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("# Published Sites");
        result.Content.Should().Contain($"| [Alpha Site](https://carcinus.org/public/alpha-site/) | `alpha-site` | First site |");
        result.Content.Should().Contain($"| [Beta Site](https://carcinus.org/public/beta-site/) | `beta-site` |  |");
        result.Content.Should().NotContain("https://carcinus.org/sites/");
    }

    [Fact]
    public async Task Handle_WhenNoSites_ShouldShowNoPublishedSites()
    {
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>()).Returns(new List<Site>());

        var sut = CreateSut();
        var result = await sut.Handle(new GetSitesMarkdownQuery(), CancellationToken.None);

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("# Published Sites");
        result.Content.Should().Contain("_No published sites yet._");
    }
}
