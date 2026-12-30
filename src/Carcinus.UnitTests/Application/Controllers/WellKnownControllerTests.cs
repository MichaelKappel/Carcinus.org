using Carcinus.Web.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Carcinus.UnitTests.Application.Controllers;

public sealed class WellKnownControllerTests
{
    private static IActionResult Asked(string? token) =>
        new WellKnownController(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OpenAi:AppsChallenge"] = token }).Build()).OpenAiChallenge();

    [Theory]
    [InlineData("a1B2-c3_d4.e5")]
    [InlineData("  a1B2-c3_d4.e5\r\n")]
    public void TheChallengeIsTheTokenAndNothingElse(string configured)
    {
        ContentResult answer = Assert.IsType<ContentResult>(Asked(configured));
        Assert.Equal("a1B2-c3_d4.e5", answer.Content);
        Assert.StartsWith("text/plain", answer.ContentType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("two words in it")]
    [InlineData("<script>\nalert(1)</script>")]
    public void WithoutAProperTokenThereIsNoSuchPage(string? configured) => Assert.IsType<NotFoundResult>(Asked(configured));
}
