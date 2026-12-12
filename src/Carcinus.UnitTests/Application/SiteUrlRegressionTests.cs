using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application;

public sealed class SiteUrlRegressionTests
{
    [Fact]
    public async Task PublishedSites_ReturnsBotNames()
    {
        ISiteRepository repo = Substitute.For<ISiteRepository>();
        global::Carcinus.Domain.Entities.Site site = new()
        {
            SiteId = Guid.NewGuid(),
            BotId = Guid.NewGuid(),
            Bot = new() { BotName = "testbot" },
            Title = "Test",
            HtmlTemplate = "<html></html>",
            IsPublished = true,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        repo.GetPublishedAsync(Arg.Any<CancellationToken>()).Returns([site]);
        GetPublishedSitesQueryHandler handler = new(repo);

        List<SiteDto> result = await handler.Handle(new GetPublishedSitesQuery(), CancellationToken.None);

        result.Should().HaveCount(1);
        result[0].BotName.Should().Be("testbot");
    }

    [Fact]
    public void SiteDto_CurrentContract_RoundtripsValues()
    {
        Guid siteId = Guid.NewGuid();
        Guid botId = Guid.NewGuid();
        DateTime created = DateTime.UtcNow.AddMinutes(-5);
        DateTime updated = DateTime.UtcNow;

        SiteDto dto = new(siteId, botId, "bot", "Title", "Desc", "<html></html>", "# md", true, created, updated, 3);

        dto.SiteId.Should().Be(siteId);
        dto.BotId.Should().Be(botId);
        dto.BotName.Should().Be("bot");
        dto.Title.Should().Be("Title");
        dto.Description.Should().Be("Desc");
        dto.HtmlTemplate.Should().Be("<html></html>");
        dto.MarkdownContent.Should().Be("# md");
        dto.IsPublished.Should().BeTrue();
        dto.CreatedUtc.Should().Be(created);
        dto.UpdatedUtc.Should().Be(updated);
        dto.Version.Should().Be(3);
    }

    [Fact]
    public void SiteDto_AllowsNullOptionalContent()
    {
        SiteDto dto = new(Guid.NewGuid(), Guid.NewGuid(), "bot", "Title", null, "<html></html>", null, false, DateTime.UtcNow, DateTime.UtcNow, 1);

        dto.Description.Should().BeNull();
        dto.MarkdownContent.Should().BeNull();
    }
}
