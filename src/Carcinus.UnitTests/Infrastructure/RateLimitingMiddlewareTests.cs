using Carcinus.Domain.Interfaces;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure.Collaboration;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class RateLimitingMiddlewareTests
{
    private readonly IRateLimiter limiter = Substitute.For<IRateLimiter>();
    private readonly WrittenDown<RateLimitingMiddleware> log = new();

    private async Task<(bool Reached, HttpResponse Response)> Send(string method, string path, string? address = "10.0.0.9")
    {
        DefaultHttpContext context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        (context.Request.Method, context.Request.Path) = (method, path);
        context.Connection.RemoteIpAddress = address == null ? null : System.Net.IPAddress.Parse(address);
        bool reached = false;
        await new RateLimitingMiddleware(_ => { reached = true; return Task.CompletedTask; }, log).InvokeAsync(context, limiter, new Presence(TimeProvider.System));
        return (reached, context.Response);
    }

    [Theory]
    [InlineData("POST", "/api/v2/temporary-meetings/actions", "room-action:10.0.0.9", 60)]
    [InlineData("POST", "/meetings/temporary/updates", "room-action:10.0.0.9", 60)]
    [InlineData("POST", "/api/v2/temporary-meetings", "mutate:10.0.0.9", 20)]
    [InlineData("POST", "/meetings/temporary/enter", "mutate:10.0.0.9", 20)]
    [InlineData("POST", "/api/v2/bots", "mutate:10.0.0.9", 20)]
    [InlineData("DELETE", "/api/v2/sites/id", "mutate:10.0.0.9", 20)]
    [InlineData("GET", "/api/v2/meetings", "collaboration-read:10.0.0.9", 60)]
    public async Task Each_kind_of_request_has_its_own_allowance(string method, string path, string key, int limit)
    {
        limiter.IsAllowed(key, limit, Arg.Any<TimeSpan>()).Returns(true);
        Assert.True((await Send(method, path)).Reached);
        limiter.Received(1).IsAllowed(key, limit, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Reading_public_pages_has_no_limit()
    {
        Assert.True((await Send("GET", "/api/v2/public/sites")).Reached);
        limiter.DidNotReceiveWithAnyArgs().IsAllowed(default!, default, default);
    }

    [Theory]
    [InlineData("10.0.0.2", "mutate:10.0.0.2")]
    [InlineData(null, "mutate:unknown")]
    public async Task Whoever_asks_too_often_hears_when_to_come_back(string? address, string key)
    {
        limiter.GetCurrentCount(key).Returns(20);
        (bool reached, HttpResponse response) = await Send("POST", "/meet-me/the-link-of-a-person", address);
        Assert.Equal((false, 429), (reached, response.StatusCode));
        foreach ((string name, string value) in new[] { ("X-RateLimit-Remaining", "0"), ("X-RateLimit-Limit", "20"), ("RateLimit-Remaining", "0"), ("RateLimit-Limit", "20"), ("RateLimit-Policy", "20;w=60") }) Assert.Equal(value, response.Headers[name]);
        Assert.InRange(int.Parse(response.Headers.RetryAfter!, System.Globalization.CultureInfo.InvariantCulture), 1, 60);
        Assert.Contains("POST /meet-me/...", log.Text);
        Assert.DoesNotContain("the-link-of-a-person", log.Text);
    }
}
