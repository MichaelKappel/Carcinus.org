using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Sites;

public sealed class GetSiteVersionHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetSiteVersionQueryHandler CreateSut()
        => new(_siteRepo);

    [Fact]
    public async Task Handle_WhenVersionExists_ShouldReturnHistoricSiteDto()
    {
        var siteId = Guid.NewGuid();
        var timestamp = new DateTime(2025, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var historicSite = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "Historic Title",
            Description = "Old description",
            HtmlTemplate = "<html>Old</html>",
            MarkdownContent = "# Old Content",
            IsPublished = false,
            Version = 2,
            CreatedUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            UpdatedUtc = timestamp
        };
        var query = new GetSiteVersionQuery { SiteId = siteId, Timestamp = timestamp };
        _siteRepo.GetVersionAtTimestampAsync(siteId, timestamp, Arg.Any<CancellationToken>())
            .Returns(historicSite);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.SiteId.Should().Be(siteId);
        result.Title.Should().Be("Historic Title");
        result.Version.Should().Be(2);
        result.UpdatedUtc.Should().Be(timestamp);
    }

    [Fact]
    public async Task Handle_WhenVersionNotFound_ShouldThrowKeyNotFoundException()
    {
        var siteId = Guid.NewGuid();
        var timestamp = new DateTime(2025, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var query = new GetSiteVersionQuery { SiteId = siteId, Timestamp = timestamp };
        _siteRepo.GetVersionAtTimestampAsync(siteId, timestamp, Arg.Any<CancellationToken>())
            .Returns((Site?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFoundRollback);
    }
}
