using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Sites;

public sealed class GetSiteByIdHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetSiteByIdQueryHandler CreateSut()
        => new(_siteRepo);

    [Fact]
    public async Task Handle_WhenSiteExists_ShouldReturnSiteDto()
    {
        var siteId = Guid.NewGuid();
        var botId = Guid.NewGuid();
        var createdUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var updatedUtc = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var site = new Site
        {
            SiteId = siteId,
            BotId = botId,
            Title = "My Site",
            Description = "A test site",
            HtmlTemplate = "<html>{{Content}}</html>",
            MarkdownContent = "# Hello",
            IsPublished = true,
            Version = 3,
            CreatedUtc = createdUtc,
            UpdatedUtc = updatedUtc
        };
        var query = new GetSiteByIdQuery { SiteId = siteId };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.SiteId.Should().Be(siteId);
        result.BotId.Should().Be(botId);
        result.Title.Should().Be("My Site");
        result.Description.Should().Be("A test site");
        result.HtmlTemplate.Should().Be("<html>{{Content}}</html>");
        result.MarkdownContent.Should().Be("# Hello");
        result.IsPublished.Should().BeTrue();
        result.Version.Should().Be(3);
        result.CreatedUtc.Should().Be(createdUtc);
        result.UpdatedUtc.Should().Be(updatedUtc);
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        var siteId = Guid.NewGuid();
        var query = new GetSiteByIdQuery { SiteId = siteId };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>())
            .Returns((Site?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }
}
