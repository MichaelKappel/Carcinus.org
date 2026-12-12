using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Sites;
using Carcinus.Web.Controllers;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Controllers;

public sealed class AgentDiscoveryControllerTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    private AgentDiscoveryController CreateSut() => new(_mediator);

    [Fact]
    public async Task GetAgentJson_WhenSiteExists_ReturnsOkWithFullMetadata()
    {
        var siteId = Guid.NewGuid();
        var botId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var site = new SiteDto(siteId, botId, "my-bot", "My Bot", "A test bot",
            "<html>{{Content}}</html>", "# Bot", true, now, now, 3);
        _mediator.Send(Arg.Is<GetSiteByBotNameQuery>(q => q.BotName == "my-bot"),
            Arg.Any<CancellationToken>()).Returns(site);

        var sut = CreateSut();
        var result = await sut.GetAgentJson("my-bot");

        result.Should().BeOfType<OkObjectResult>();
        var ok = (OkObjectResult)result;
        ok.StatusCode.Should().Be(200);
        ok.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task GetAgentJson_WhenSiteNotFound_ReturnsNotFound()
    {
        _mediator.Send(Arg.Any<GetSiteByBotNameQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<SiteDto>(new KeyNotFoundException()));

        var sut = CreateSut();
        var result = await sut.GetAgentJson("unknown");

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task GetAgentJson_WithEmptyBotName_ReturnsNotFound()
    {
        var sut = CreateSut();
        var result = await sut.GetAgentJson("");

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task GetAgentJson_WithWhitespaceBotName_ReturnsNotFound()
    {
        var sut = CreateSut();
        var result = await sut.GetAgentJson("   ");

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task GetAgentJson_ReturnsCorrectRuntimeAttribution()
    {
        var siteId = Guid.NewGuid();
        var botId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var site = new SiteDto(siteId, botId, "attribution-bot", "Bot A", "Desc",
            "<html>{{Content}}</html>", null, true, now, now, 1);
        _mediator.Send(Arg.Any<GetSiteByBotNameQuery>(), Arg.Any<CancellationToken>()).Returns(site);

        var sut = CreateSut();
        var result = await sut.GetAgentJson("attribution-bot");

        var ok = (OkObjectResult)result;
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        json.Should().Contain("Carcinus.org");
        json.Should().Contain("LocalEndpoint.com");
        json.Should().Contain("UAIX.org");
    }

    [Fact]
    public async Task GetLlmsTxt_WhenSiteExists_ReturnsPlainText()
    {
        var siteId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var site = new SiteDto(siteId, Guid.NewGuid(), "llm-bot", "LLM Bot", "LLM desc",
            "<html>{{Content}}</html>", "# Test", true, now, now, 1);
        _mediator.Send(Arg.Any<GetSiteByBotNameQuery>(), Arg.Any<CancellationToken>()).Returns(site);

        var sut = CreateSut();
        var result = await sut.GetLlmsTxt("llm-bot");

        result.Should().BeOfType<ContentResult>();
        var content = (ContentResult)result;
        content.ContentType.Should().Contain("text/plain");
        content.Content.Should().Contain("LLM Bot");
        content.Content.Should().Contain("Carcinus.org");
    }

    [Fact]
    public async Task GetLlmsTxt_WhenSiteNotFound_ReturnsNotFound()
    {
        _mediator.Send(Arg.Any<GetSiteByBotNameQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<SiteDto>(new KeyNotFoundException()));

        var sut = CreateSut();
        var result = await sut.GetLlmsTxt("nope");

        result.Should().BeOfType<NotFoundResult>();
    }
}
