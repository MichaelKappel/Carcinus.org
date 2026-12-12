using Carcinus.Infrastructure.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class CorrelationIdMiddlewareTests
{
    [Fact]
    public async Task SetsTraceIdentifier_WhenNoHeaderPresent()
    {
        var ctx = new DefaultHttpContext();
        var nextCalled = false;
        RequestDelegate next = _ => { nextCalled = true; return Task.CompletedTask; };
        var mw = new CorrelationIdMiddleware(next);

        await mw.InvokeAsync(ctx);

        nextCalled.Should().BeTrue();
        ctx.TraceIdentifier.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task UsesExistingHeader_WhenPresent()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers["X-Correlation-Id"] = "abc123";
        var nextCalled = false;
        RequestDelegate next = _ => { nextCalled = true; return Task.CompletedTask; };
        var mw = new CorrelationIdMiddleware(next);

        await mw.InvokeAsync(ctx);

        nextCalled.Should().BeTrue();
        ctx.TraceIdentifier.Should().Be("abc123");
    }

    [Fact]
    public async Task GeneratesNewId_WhenEmpty()
    {
        var ctx = new DefaultHttpContext();
        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new CorrelationIdMiddleware(next);

        await mw.InvokeAsync(ctx);

        ctx.TraceIdentifier.Should().NotBeNullOrWhiteSpace();
        ctx.TraceIdentifier.Length.Should().Be(32);
    }
}

public sealed class ContentSecurityPolicyMiddlewareTests
{
    [Fact]
    public async Task CallsNext()
    {
        var ctx = new DefaultHttpContext();
        var called = false;
        RequestDelegate next = _ => { called = true; return Task.CompletedTask; };
        var mw = new ContentSecurityPolicyMiddleware(next);

        await mw.InvokeAsync(ctx);

        called.Should().BeTrue();
    }
}

public sealed class ResponseCacheMiddlewareTests
{
    [Fact]
    public async Task CallsNext()
    {
        var ctx = new DefaultHttpContext();
        var logger = Substitute.For<ILogger<ResponseCacheMiddleware>>();
        var called = false;
        RequestDelegate next = _ => { called = true; return Task.CompletedTask; };
        var mw = new ResponseCacheMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        called.Should().BeTrue();
    }
}
