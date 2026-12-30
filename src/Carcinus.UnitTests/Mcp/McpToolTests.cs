using System.Text.Json;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.McpServer.Tools;
using FluentAssertions;
using Carcinus.Application.Messaging;
using NSubstitute;

namespace Carcinus.UnitTests.Mcp;

public sealed class SiteToolsTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly JsonSerializerOptions _opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [Fact]
    public async Task CreateSite_ReturnsJson()
    {
        SiteDto site = new SiteDto(
            Guid.NewGuid(), Guid.NewGuid(), "newbot", "Title", "Desc",
            "<html></html>", null, false, DateTime.UtcNow, DateTime.UtcNow, 1);
        _mediator.Send(Arg.Any<CreateSiteCommand>(), Arg.Any<CancellationToken>()).Returns(site);

        string json = await SiteTools.CreateSite(_mediator, "newbot", "Title", "Desc", "<html></html>", null, "token");

        json.Should().Contain("newbot");
    }

    [Fact]
    public async Task UpdateSite_ReturnsJson()
    {
        SiteDto site = MakeSite();
        _mediator.Send(Arg.Any<UpdateSiteCommand>(), Arg.Any<CancellationToken>()).Returns(site);

        string json = await SiteTools.UpdateSite(_mediator, site.SiteId.ToString(), "bot", "token");

        json.Should().Contain(site.SiteId.ToString());
    }

    [Fact]
    public async Task PublishSite_ReturnsJson()
    {
        _mediator.Send(Arg.Any<PublishSiteCommand>(), Arg.Any<CancellationToken>()).Returns("/public/testbot/");

        string json = await SiteTools.PublishSite(_mediator, Guid.NewGuid().ToString(), "bot", "token");

        json.Should().Contain("published");
        json.Should().Contain("true");
    }

    [Fact]
    public async Task DeleteSite_ReturnsJson()
    {
        string siteId = Guid.NewGuid().ToString();
        string json = await SiteTools.DeleteSite(_mediator, siteId, "bot", "token");

        json.Should().Contain("deleted");
        json.Should().Contain("true");
        json.Should().Contain(siteId);
    }

    private static SiteDto MakeSite() => new(
        SiteId: Guid.NewGuid(),
        BotId: Guid.NewGuid(),
        BotName: "testbot",
        Title: "My Site",
        Description: "A test site",
        HtmlTemplate: "<html></html>",
        MarkdownContent: null,
        IsPublished: true,
        CreatedUtc: DateTime.UtcNow,
        UpdatedUtc: DateTime.UtcNow,
        Version: 1
    );
}
