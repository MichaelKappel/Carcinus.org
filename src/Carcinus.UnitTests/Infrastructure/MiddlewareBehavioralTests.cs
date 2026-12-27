using System.Text;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class AuditMiddlewareTests
{
    [Fact]
    public async Task GetRequests_AreNotAudited()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "GET";
        ctx.Request.Path = "/test";
        var logger = Substitute.For<ILogger<AuditMiddleware>>();
        var auditLogger = Substitute.For<IAuditLogger>();

        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new AuditMiddleware(next, logger);
        await mw.InvokeAsync(ctx, auditLogger);

        await auditLogger.DidNotReceive().LogAsync(Arg.Any<AuditEntry>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostRequests_AreAudited()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = "/api/bots";
        ctx.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.168.1.1");
        ctx.Request.Headers.UserAgent = "TestAgent/1.0";
        var logger = Substitute.For<ILogger<AuditMiddleware>>();
        var auditLogger = Substitute.For<IAuditLogger>();

        RequestDelegate next = _ =>
        {
            ctx.Response.StatusCode = 201;
            return Task.CompletedTask;
        };
        var mw = new AuditMiddleware(next, logger);
        await mw.InvokeAsync(ctx, auditLogger);

        await auditLogger.Received(1).LogAsync(
            Arg.Is<AuditEntry>(e => e.EntityType == "HttpRequest" && e.Action == "POST unmatched"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PutRequests_AreAudited()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "PUT";
        ctx.Request.Path = "/api/sites";
        var logger = Substitute.For<ILogger<AuditMiddleware>>();
        var auditLogger = Substitute.For<IAuditLogger>();

        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new AuditMiddleware(next, logger);
        await mw.InvokeAsync(ctx, auditLogger);

        await auditLogger.Received(1).LogAsync(
            Arg.Is<AuditEntry>(e => e.Action == "PUT unmatched"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteRequests_AreAudited()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "DELETE";
        ctx.Request.Path = "/api/sites/id";
        var logger = Substitute.For<ILogger<AuditMiddleware>>();
        var auditLogger = Substitute.For<IAuditLogger>();

        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new AuditMiddleware(next, logger);
        await mw.InvokeAsync(ctx, auditLogger);

        await auditLogger.Received(1).LogAsync(
            Arg.Is<AuditEntry>(e => e.EntityType == "HttpRequest"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RawUserAgent_IsNotPersisted()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = "/api/test";
        string longUa = new('x', 600);
        ctx.Request.Headers.UserAgent = longUa;
        var logger = Substitute.For<ILogger<AuditMiddleware>>();
        var auditLogger = Substitute.For<IAuditLogger>();

        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new AuditMiddleware(next, logger);
        await mw.InvokeAsync(ctx, auditLogger);

        await auditLogger.Received(1).LogAsync(
            Arg.Is<AuditEntry>(e => e.UserAgent == null && e.ActorId == "unverified"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuditLoggerException_IsLoggedAndSwallowed()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = "/api/test";
        ctx.Response.StatusCode = 200;
        var logger = Substitute.For<ILogger<AuditMiddleware>>();
        var auditLogger = Substitute.For<IAuditLogger>();
        auditLogger.LogAsync(Arg.Any<AuditEntry>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new Exception("db down")));

        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new AuditMiddleware(next, logger);
        await mw.InvokeAsync(ctx, auditLogger);

        logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ResponseStatus_IsLogged()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "GET";
        ctx.Request.Path = "/health";
        ctx.Response.StatusCode = 200;
        var logger = Substitute.For<ILogger<AuditMiddleware>>();
        var auditLogger = Substitute.For<IAuditLogger>();

        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new AuditMiddleware(next, logger);
        await mw.InvokeAsync(ctx, auditLogger);

        logger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o!.ToString()!.Contains("GET") && o.ToString()!.Contains("200")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }
}

public sealed class RateLimitingMiddlewareTests
{
    [Theory]
    [InlineData("/api/v2/temporary-meetings/actions", "room-action:10.0.0.9", 60)]
    [InlineData("/meetings/temporary/updates", "room-action:10.0.0.9", 60)]
    [InlineData("/api/v2/temporary-meetings", "mutate:10.0.0.9", 20)]
    [InlineData("/meetings/temporary/enter", "mutate:10.0.0.9", 20)]
    public async Task Room_actions_have_their_own_allowance_and_entry_does_not(string path, string key, int limit)
    {
        var limiter = Substitute.For<IRateLimiter>();
        limiter.IsAllowed(key, limit, Arg.Any<TimeSpan>()).Returns(true);
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = path;
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.9");
        bool reached = false;
        await new RateLimitingMiddleware(_ => { reached = true; return Task.CompletedTask; }, Substitute.For<ILogger<RateLimitingMiddleware>>())
            .InvokeAsync(context, limiter, new Carcinus.Infrastructure.Collaboration.Presence(TimeProvider.System));
        reached.Should().BeTrue();
    }

    [Fact]
    public async Task GetRequests_BypassRateLimit()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "GET";
        ctx.Request.Path = "/api/sites";
        var logger = Substitute.For<ILogger<RateLimitingMiddleware>>();
        var rateLimiter = Substitute.For<IRateLimiter>();
        var nextCalled = false;
        RequestDelegate next = _ => { nextCalled = true; return Task.CompletedTask; };

        var mw = new RateLimitingMiddleware(next, logger);
        await mw.InvokeAsync(ctx, rateLimiter, new Carcinus.Infrastructure.Collaboration.Presence(TimeProvider.System));

        nextCalled.Should().BeTrue();
        rateLimiter.DidNotReceive().IsAllowed(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<TimeSpan>());
    }

    [Fact]
    public async Task PostRequests_UnderLimit_NextCalled()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = "/api/bots";
        ctx.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.1");
        var logger = Substitute.For<ILogger<RateLimitingMiddleware>>();
        var rateLimiter = Substitute.For<IRateLimiter>();
        rateLimiter.IsAllowed("mutate:10.0.0.1", 20, Arg.Any<TimeSpan>()).Returns(true);
        rateLimiter.GetCurrentCount("mutate:10.0.0.1").Returns(3);
        var nextCalled = false;
        RequestDelegate next = _ => { nextCalled = true; return Task.CompletedTask; };

        var mw = new RateLimitingMiddleware(next, logger);
        await mw.InvokeAsync(ctx, rateLimiter, new Carcinus.Infrastructure.Collaboration.Presence(TimeProvider.System));

        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task PostRequests_OverLimit_Returns429()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = "/api/bots";
        ctx.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.2");
        ctx.Response.Body = new MemoryStream();
        var logger = Substitute.For<ILogger<RateLimitingMiddleware>>();
        var rateLimiter = Substitute.For<IRateLimiter>();
        rateLimiter.IsAllowed("mutate:10.0.0.2", 20, Arg.Any<TimeSpan>()).Returns(false);
        rateLimiter.GetCurrentCount("mutate:10.0.0.2").Returns(20);
        var nextCalled = false;
        RequestDelegate next = _ => { nextCalled = true; return Task.CompletedTask; };

        var mw = new RateLimitingMiddleware(next, logger);
        await mw.InvokeAsync(ctx, rateLimiter, new Carcinus.Infrastructure.Collaboration.Presence(TimeProvider.System));

        nextCalled.Should().BeFalse();
        ctx.Response.StatusCode.Should().Be(429);
        ctx.Response.Headers["X-RateLimit-Remaining"].Should().BeEquivalentTo(["0"]);
        ctx.Response.Headers["X-RateLimit-Limit"].Should().BeEquivalentTo(["20"]);
        ctx.Response.Headers["RateLimit-Remaining"].Should().BeEquivalentTo(["0"]);
        ctx.Response.Headers["RateLimit-Limit"].Should().BeEquivalentTo(["20"]);
        ctx.Response.Headers["RateLimit-Policy"].Should().BeEquivalentTo(["20;w=60"]);
        ctx.Response.Headers.RetryAfter.Should().NotBeEmpty();
    }

    [Fact]
    public async Task DeleteRequests_UnderLimit_NextCalled()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "DELETE";
        ctx.Request.Path = "/api/sites/id";
        ctx.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.3");
        var logger = Substitute.For<ILogger<RateLimitingMiddleware>>();
        var rateLimiter = Substitute.For<IRateLimiter>();
        rateLimiter.IsAllowed("mutate:10.0.0.3", 20, Arg.Any<TimeSpan>()).Returns(true);
        rateLimiter.GetCurrentCount("mutate:10.0.0.3").Returns(5);
        var nextCalled = false;
        RequestDelegate next = _ => { nextCalled = true; return Task.CompletedTask; };

        var mw = new RateLimitingMiddleware(next, logger);
        await mw.InvokeAsync(ctx, rateLimiter, new Carcinus.Infrastructure.Collaboration.Presence(TimeProvider.System));

        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task UnknownIp_UsesFallbackKey()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = "/api/bots";
        ctx.Response.Body = new MemoryStream();
        var logger = Substitute.For<ILogger<RateLimitingMiddleware>>();
        var rateLimiter = Substitute.For<IRateLimiter>();
        rateLimiter.IsAllowed("mutate:unknown", 20, Arg.Any<TimeSpan>()).Returns(false);
        rateLimiter.GetCurrentCount("mutate:unknown").Returns(20);

        RequestDelegate next = _ => Task.CompletedTask;
        var mw = new RateLimitingMiddleware(next, logger);
        await mw.InvokeAsync(ctx, rateLimiter, new Carcinus.Infrastructure.Collaboration.Presence(TimeProvider.System));

        ctx.Response.StatusCode.Should().Be(429);
    }
}

public sealed class StructuredErrorResponseMiddlewareTests
{
    [Fact]
    public async Task NormalResponse_PassesThrough()
    {
        var ctx = new DefaultHttpContext();
        var nextCalled = false;
        RequestDelegate next = _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task KeyNotFoundException_Returns404()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new KeyNotFoundException("BOT_NOT_FOUND"));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task UnauthorizedAccessException_Returns401()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new UnauthorizedAccessException("INVALID_WRITE_TOKEN"));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task InvalidOperationException_Returns409()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new InvalidOperationException("BOT_ALREADY_EXISTS"));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task ArgumentException_Returns400()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new ArgumentException("VALIDATION_FAILED"));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task GenericException_Returns500()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new Exception("boom"));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(500);
    }

    [Fact]
    public async Task ErrorResponse_HasProblemJsonContentType()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new KeyNotFoundException("SITE_NOT_FOUND"));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.ContentType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task KnownErrorCode_UsesCatalogEntry()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new KeyNotFoundException(ErrorCodes.BotNotFound));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(ctx.Response.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync();
        body.Should().Contain("Bot Not Found");
        body.Should().Contain("\"statusCode\"");
    }

    [Fact]
    public async Task UnknownErrorCode_FallsBackToGeneric()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate next = _ => Task.FromException(new KeyNotFoundException("UNKNOWN_CODE"));
        var logger = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
        var mw = new StructuredErrorResponseMiddleware(next, logger);

        await mw.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(404);
    }
}
