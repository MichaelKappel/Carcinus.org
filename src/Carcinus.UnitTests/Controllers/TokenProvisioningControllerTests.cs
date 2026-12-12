using Carcinus.Infrastructure.Persistence;
using Carcinus.Web.Controllers.Api.V2;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.UnitTests.Controllers;

public sealed class TokenProvisioningControllerTests
{
    [Fact]
    public void RequestToken_FirstRequest_ReturnsRateLimitHeaders()
    {
        TokenProvisioningController sut = CreateSut();

        IActionResult result = sut.RequestToken($"agent-{Guid.NewGuid():N}");

        result.Should().BeOfType<OkObjectResult>();
        sut.Response.Headers["X-RateLimit-Limit"].Should().BeEquivalentTo(["1"]);
        sut.Response.Headers["X-RateLimit-Remaining"].Should().BeEquivalentTo(["0"]);
        sut.Response.Headers["RateLimit-Limit"].Should().BeEquivalentTo(["1"]);
        sut.Response.Headers["RateLimit-Remaining"].Should().BeEquivalentTo(["0"]);
        sut.Response.Headers["RateLimit-Policy"].Should().BeEquivalentTo(["1;w=3600"]);
        sut.Response.Headers.RetryAfter.Should().BeEmpty();
    }

    [Fact]
    public void RequestToken_RepeatedRequest_Returns429WithRetryHeaders()
    {
        TokenProvisioningController sut = CreateSut();
        string agent = $"agent-{Guid.NewGuid():N}";
        sut.RequestToken(agent);

        IActionResult result = sut.RequestToken(agent);

        ObjectResult response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        sut.Response.Headers["X-RateLimit-Limit"].Should().BeEquivalentTo(["1"]);
        sut.Response.Headers["X-RateLimit-Remaining"].Should().BeEquivalentTo(["0"]);
        sut.Response.Headers["RateLimit-Limit"].Should().BeEquivalentTo(["1"]);
        sut.Response.Headers["RateLimit-Remaining"].Should().BeEquivalentTo(["0"]);
        sut.Response.Headers["RateLimit-Policy"].Should().BeEquivalentTo(["1;w=3600"]);
        sut.Response.Headers.RetryAfter.Should().NotBeEmpty();
    }

    private static TokenProvisioningController CreateSut()
    {
        DbContextOptions<SiteFactoryDbContext> options = new DbContextOptionsBuilder<SiteFactoryDbContext>()
            .UseInMemoryDatabase($"TokenProvisioning_{Guid.NewGuid():N}")
            .Options;
        SiteFactoryDbContext db = new(options);
        return new TokenProvisioningController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }
}
