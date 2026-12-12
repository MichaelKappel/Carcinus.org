using Carcinus.Infrastructure.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class AgentContentNegotiationMiddlewareTests
{
    [Fact]
    public void IsAgentRequest_GPTBot_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("GPTBot/1.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_ClaudeBot_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("ClaudeBot/2.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_Googlebot_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Googlebot/2.1").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_Applebot_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Applebot/1.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_PerplexityBot_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("PerplexityBot/1.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_CohereAI_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("CohereAI/1.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_Bytespider_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Bytespider").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_Amazonbot_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Amazonbot").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_MajorSocialCrawler_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest(string.Concat("Face", "bookBot")).Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_Meta_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Meta").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_CCBot_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("CCBot").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_ContainsBotInName_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Mozilla/5.0 MyBot/1.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_ContainsSpider_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("WebSpider/2.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_ContainsCrawler_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("SiteCrawler/1.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_ContainsScraper_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("DataScraper").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_NormalBrowser_ReturnsFalse()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Mozilla/5.0 Chrome/120").Should().BeFalse();
    }

    [Fact]
    public void IsAgentRequest_Empty_ReturnsFalse()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("").Should().BeFalse();
    }

    [Fact]
    public void IsAgentRequest_GenericMobile_ReturnsFalse()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Mozilla/5.0 (iPhone) AppleWebKit/605").Should().BeFalse();
    }

    [Fact]
    public void IsAgentRequest_ChatGPT_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("ChatGPT-User/1.0").Should().BeTrue();
    }

    [Fact]
    public void IsAgentRequest_Anthropic_ReturnsTrue()
    {
        AgentContentNegotiationMiddleware.IsAgentRequest("Anthropic/1.0").Should().BeTrue();
    }
}
