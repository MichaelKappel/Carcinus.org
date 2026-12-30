using Carcinus.Application.PublicRead;
using Carcinus.Web.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
namespace Carcinus.UnitTests.Application.Controllers;
public sealed class AgentDiscoveryControllerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Discovery_RequiresPublishedMetadata(bool published)
    {
        IPublicSiteReadRepository repo = Substitute.For<IPublicSiteReadRepository>();
        repo.FindAsync("my-bot", Arg.Any<CancellationToken>()).Returns(new PublicSiteCandidate[] { new("my-bot", "My Bot", "Description", DateTime.UtcNow, published) });
        AgentDiscoveryController sut = new AgentDiscoveryController(new PublicReadService(repo, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin(null)));
        IActionResult json = await sut.GetAgentJson("my-bot");
        IActionResult text = await sut.GetLlmsTxt("my-bot");
        if (published) { json.Should().BeOfType<OkObjectResult>(); text.Should().BeOfType<ContentResult>(); }
        else { json.Should().BeOfType<NotFoundResult>(); text.Should().BeOfType<NotFoundResult>(); }
    }
    [Fact]
    public async Task Discovery_OutageIs503()
    {
        IPublicSiteReadRepository repo = Substitute.For<IPublicSiteReadRepository>();
        repo.FindAsync("my-bot", Arg.Any<CancellationToken>()).Returns(Task.FromException<IReadOnlyList<PublicSiteCandidate>>(new PublicReadUnavailableException()));
        AgentDiscoveryController sut = new AgentDiscoveryController(new PublicReadService(repo, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin(null)));
        (await sut.GetAgentJson("my-bot")).Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(503);
    }
}
