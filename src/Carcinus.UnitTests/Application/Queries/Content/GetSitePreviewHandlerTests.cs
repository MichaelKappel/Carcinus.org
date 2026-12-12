using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Content;

public sealed class GetSitePreviewHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();

    private GetSitePreviewQueryHandler CreateSut()
        => new(_siteRepo);

    [Fact]
    public async Task Handle_WhenSiteExists_ShouldReturnHtmlWithContentReplaced()
    {
        var siteId = Guid.NewGuid();
        var site = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "My Site",
            HtmlTemplate = "<html><body>{{Content}}</body></html>",
            MarkdownContent = "# Hello World"
        };
        var query = new GetSitePreviewQuery { SiteId = siteId };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.Content.Should().Be("<html><body># Hello World</body></html>");
        result.ContentType.Should().Be("text/html");
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        var siteId = Guid.NewGuid();
        var query = new GetSitePreviewQuery { SiteId = siteId };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns((Site?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }

    [Fact]
    public async Task Handle_WhenMarkdownContentIsNull_ShouldReplaceWithEmptyString()
    {
        var siteId = Guid.NewGuid();
        var site = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "My Site",
            HtmlTemplate = "<html><body>{{Content}}</body></html>",
            MarkdownContent = null
        };
        var query = new GetSitePreviewQuery { SiteId = siteId };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.Content.Should().Be("<html><body></body></html>");
        result.ContentType.Should().Be("text/html");
    }
}
