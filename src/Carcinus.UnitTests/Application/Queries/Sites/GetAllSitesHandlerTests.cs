using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Sites;

public sealed class GetAllSitesHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetAllSitesQueryHandler CreateSut()
        => new(_siteRepo);

    [Fact]
    public async Task Handle_WhenSitesExist_ShouldReturnAllSites()
    {
        var site1 = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Site One",
            Description = "First site",
            HtmlTemplate = "<html>1</html>",
            MarkdownContent = "# One",
            IsPublished = true,
            Version = 1,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        var site2 = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Title = "Site Two",
            Description = null,
            HtmlTemplate = "<html>2</html>",
            MarkdownContent = null,
            IsPublished = false,
            Version = 2,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        _siteRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Site> { site1, site2 });

        var sut = CreateSut();
        var result = await sut.Handle(new GetAllSitesQuery(), CancellationToken.None);

        result.Should().HaveCount(2);
        result[0].Title.Should().Be("Site One");
        result[0].IsPublished.Should().BeTrue();
        result[1].Title.Should().Be("Site Two");
        result[1].IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenNoSites_ShouldReturnEmptyList()
    {
        _siteRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Site>());

        var sut = CreateSut();
        var result = await sut.Handle(new GetAllSitesQuery(), CancellationToken.None);

        result.Should().BeEmpty();
    }
}
