using System.Text.Json;
using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using Carcinus.Application.Queries.Content;
using Carcinus.Application.Queries.Sites;
using Carcinus.McpServer.Tools;
using FluentAssertions;
using MediatR;
using NSubstitute;

namespace Carcinus.UnitTests.Mcp;

public sealed class SiteToolsTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly JsonSerializerOptions _opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [Fact]
    public async Task ListPublishedSites_ReturnsJson()
    {
        var sites = new List<SiteDto> { MakeSite() };
        _mediator.Send(Arg.Any<GetPublishedSitesQuery>(), Arg.Any<CancellationToken>()).Returns(sites);

        var json = await SiteTools.ListPublishedSites(_mediator);

        json.Should().Contain("testbot");
        json.Should().Contain("My Site");
    }

    [Fact]
    public async Task ListAllSites_ReturnsJson()
    {
        var sites = new List<SiteDto> { MakeSite() };
        _mediator.Send(Arg.Any<GetAllSitesQuery>(), Arg.Any<CancellationToken>()).Returns(sites);

        var json = await SiteTools.ListAllSites(_mediator);

        json.Should().Contain("testbot");
    }

    [Fact]
    public async Task GetSiteById_ReturnsJson()
    {
        var site = MakeSite();
        _mediator.Send(Arg.Any<GetSiteByIdQuery>(), Arg.Any<CancellationToken>()).Returns(site);

        var json = await SiteTools.GetSiteById(_mediator, site.SiteId.ToString());

        json.Should().Contain(site.SiteId.ToString());
    }

    [Fact]
    public async Task GetSiteByBotName_ReturnsJson()
    {
        var site = MakeSite();
        _mediator.Send(Arg.Any<GetSiteByBotNameQuery>(), Arg.Any<CancellationToken>()).Returns(site);

        var json = await SiteTools.GetSiteByBotName(_mediator, "testbot");

        json.Should().Contain("testbot");
    }

    [Fact]
    public async Task CreateSite_ReturnsJson()
    {
        var site = new SiteDto(
            Guid.NewGuid(), Guid.NewGuid(), "newbot", "Title", "Desc",
            "<html></html>", null, false, DateTime.UtcNow, DateTime.UtcNow, 1);
        _mediator.Send(Arg.Any<CreateSiteCommand>(), Arg.Any<CancellationToken>()).Returns(site);

        var json = await SiteTools.CreateSite(_mediator, "newbot", "Title", "Desc", "<html></html>", null, "token");

        json.Should().Contain("newbot");
    }

    [Fact]
    public async Task UpdateSite_ReturnsJson()
    {
        var site = MakeSite();
        _mediator.Send(Arg.Any<UpdateSiteCommand>(), Arg.Any<CancellationToken>()).Returns(site);

        var json = await SiteTools.UpdateSite(_mediator, site.SiteId.ToString(), "bot", "token");

        json.Should().Contain(site.SiteId.ToString());
    }

    [Fact]
    public async Task PublishSite_ReturnsJson()
    {
        _mediator.Send(Arg.Any<PublishSiteCommand>(), Arg.Any<CancellationToken>()).Returns("/public/testbot/");

        var json = await SiteTools.PublishSite(_mediator, Guid.NewGuid().ToString(), "bot", "token");

        json.Should().Contain("published");
        json.Should().Contain("true");
    }

    [Fact]
    public async Task DeleteSite_ReturnsJson()
    {
        var siteId = Guid.NewGuid().ToString();
        var json = await SiteTools.DeleteSite(_mediator, siteId, "bot", "token");

        json.Should().Contain("deleted");
        json.Should().Contain("true");
        json.Should().Contain(siteId);
    }

    [Fact]
    public async Task GetSiteVersionAtTimestamp_ReturnsJson()
    {
        var site = MakeSite();
        _mediator.Send(Arg.Any<GetSiteVersionQuery>(), Arg.Any<CancellationToken>()).Returns(site);

        var json = await SiteTools.GetSiteVersionAtTimestamp(_mediator, site.SiteId.ToString(), "2026-05-25T12:00:00Z");

        json.Should().Contain(site.SiteId.ToString());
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

public sealed class BotToolsTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    [Fact]
    public async Task RegisterBot_ReturnsJson()
    {
        var botId = Guid.NewGuid();
        var dto = new BotRegistrationResponse(botId, "mybot", "write-token", "e@e.com", DateTime.UtcNow, DateTime.UtcNow);
        _mediator.Send(Arg.Any<RegisterBotCommand>(), Arg.Any<CancellationToken>()).Returns(dto);

        var json = await BotTools.RegisterBot(_mediator, "mybot", "e@e.com");

        json.Should().Contain("mybot");
        json.Should().Contain("write-token");
    }

    [Fact]
    public async Task RegisterBot_NoEmail_ReturnsJson()
    {
        var dto = new BotRegistrationResponse(Guid.NewGuid(), "mybot", "token", null, DateTime.UtcNow, DateTime.UtcNow);
        _mediator.Send(Arg.Any<RegisterBotCommand>(), Arg.Any<CancellationToken>()).Returns(dto);

        var json = await BotTools.RegisterBot(_mediator, "mybot");

        json.Should().Contain("mybot");
    }

    [Fact]
    public async Task GetBotById_ReturnsJson()
    {
        var id = Guid.NewGuid();
        var dto = new BotDto(id, "bot", DateTime.UtcNow, DateTime.UtcNow);
        _mediator.Send(Arg.Any<GetBotByIdQuery>(), Arg.Any<CancellationToken>()).Returns(dto);

        var json = await BotTools.GetBotById(_mediator, id.ToString());

        json.Should().Contain(id.ToString());
    }

    [Fact]
    public async Task GetBotByName_ReturnsJson()
    {
        var dto = new BotDto(Guid.NewGuid(), "testbot", DateTime.UtcNow, DateTime.UtcNow);
        _mediator.Send(Arg.Any<GetBotByBotNameQuery>(), Arg.Any<CancellationToken>()).Returns(dto);

        var json = await BotTools.GetBotByName(_mediator, "testbot");

        json.Should().Contain("testbot");
        json.Should().NotContain("contactEmail").And.NotContain("e@e.com");
    }
}

public sealed class ContentToolsTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    [Fact]
    public async Task GetLlmstxt_ReturnsContent()
    {
        _mediator.Send(Arg.Any<GetLlmstxtQuery>(), Arg.Any<CancellationToken>()).Returns(new LLMTextResponse("# Carcinus", "text/markdown"));

        var result = await ContentTools.GetLlmstxt(_mediator);

        result.Should().Be("# Carcinus");
    }

    [Fact]
    public async Task GetLlmstxtFull_ReturnsContent()
    {
        _mediator.Send(Arg.Any<GetLlmstxtFullQuery>(), Arg.Any<CancellationToken>()).Returns(new LLMTextResponse("Full content", "text/markdown"));

        var result = await ContentTools.GetLlmstxtFull(_mediator);

        result.Should().Be("Full content");
    }

    [Fact]
    public async Task GetInstructions_ReturnsContent()
    {
        _mediator.Send(Arg.Any<GetInstructionsQuery>(), Arg.Any<CancellationToken>()).Returns(new LLMTextResponse("# Instructions", "text/markdown"));

        var result = await ContentTools.GetInstructions(_mediator);

        result.Should().Be("# Instructions");
    }

    [Fact]
    public async Task GetSitesMd_ReturnsContent()
    {
        _mediator.Send(Arg.Any<GetSitesMarkdownQuery>(), Arg.Any<CancellationToken>()).Returns(new LLMTextResponse("| Site | Bot |\n|---|---|", "text/markdown"));

        var result = await ContentTools.GetSitesMd(_mediator);

        result.Should().Contain("| Site | Bot |");
    }
}
