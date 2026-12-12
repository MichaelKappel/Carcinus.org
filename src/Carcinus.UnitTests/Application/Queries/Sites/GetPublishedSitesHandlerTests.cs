using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Sites;

public sealed class GetPublishedSitesHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetPublishedSitesQueryHandler CreateSut()
        => new(_siteRepo);

    [Fact]
    public async Task Handle_WhenPublishedSitesExist_ShouldReturnPublishedSites()
    {
        var publishedSite = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Published Site",
            Description = "A published site",
            HtmlTemplate = "<html>Pub</html>",
            MarkdownContent = "# Published",
            IsPublished = true,
            Version = 1,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        var unpublishedSite = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Unpublished Site",
            HtmlTemplate = "<html>Unpub</html>",
            IsPublished = false,
            Version = 1,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Site> { publishedSite });

        var sut = CreateSut();
        var result = await sut.Handle(new GetPublishedSitesQuery(), CancellationToken.None);

        result.Should().HaveCount(1);
        result[0].Title.Should().Be("Published Site");
        result[0].IsPublished.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenNoPublishedSites_ShouldReturnEmptyList()
    {
        _siteRepo.GetPublishedAsync(Arg.Any<CancellationToken>()).Returns(new List<Site>());

        var sut = CreateSut();
        var result = await sut.Handle(new GetPublishedSitesQuery(), CancellationToken.None);

        result.Should().BeEmpty();
    }
}
