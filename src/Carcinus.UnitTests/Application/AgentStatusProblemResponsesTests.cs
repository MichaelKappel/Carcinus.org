using System.Text.Json;
using Carcinus.Web;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace Carcinus.UnitTests.Application;

public sealed class AgentStatusProblemResponsesTests
{
    [Fact]
    public async Task Api404_WritesAgentReadableProblemJson()
    {
        DefaultHttpContext ctx = NewContext("/api/v2/unknown");
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;

        bool handled = await AgentStatusProblemResponses.TryWriteAsync(ctx);

        handled.Should().BeTrue();
        ctx.Response.ContentType.Should().Be("application/problem+json");
        JsonElement body = ReadJson(ctx);
        body.GetProperty("type").GetString().Should().Be("https://carcinus.org/problems/not-found");
        body.GetProperty("status").GetInt32().Should().Be(404);
        body.GetProperty("path").GetString().Should().Be("/api/v2/unknown");
        body.GetProperty("correlationId").GetString().Should().Be("test-correlation");
        body.GetProperty("discovery").GetProperty("openApi").GetString().Should().Be("/.well-known/openapi.json");
    }

    [Fact]
    public async Task WellKnown404_WritesAgentReadableProblemJson()
    {
        DefaultHttpContext ctx = NewContext("/.well-known/missing.json");
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;

        bool handled = await AgentStatusProblemResponses.TryWriteAsync(ctx);

        handled.Should().BeTrue();
        JsonElement body = ReadJson(ctx);
        body.GetProperty("path").GetString().Should().Be("/.well-known/missing.json");
        body.GetProperty("nextStep").GetString().Should().Contain("/llms.txt");
    }

    [Fact]
    public async Task Html404_DoesNotHandleHumanPage()
    {
        DefaultHttpContext ctx = NewContext("/missing-page");
        ctx.Request.Headers.Accept = "text/html";
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;

        bool handled = await AgentStatusProblemResponses.TryWriteAsync(ctx);

        handled.Should().BeFalse();
        ctx.Response.Body.Length.Should().Be(0);
    }

    [Fact]
    public async Task Api405_IncludesAllowedMethodsAndCorrelationId()
    {
        DefaultHttpContext ctx = NewContext("/api/v2/seo/score");
        ctx.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        ctx.Response.Headers.Allow = "GET";

        bool handled = await AgentStatusProblemResponses.TryWriteAsync(ctx);

        handled.Should().BeTrue();
        JsonElement body = ReadJson(ctx);
        body.GetProperty("type").GetString().Should().Be("https://carcinus.org/problems/method-not-allowed");
        body.GetProperty("allowedMethods")[0].GetString().Should().Be("GET");
        body.GetProperty("correlationId").GetString().Should().Be("test-correlation");
    }

    [Fact]
    public async Task OriginalRequestPath_IsUsedAfterApiPrefixRewrite()
    {
        DefaultHttpContext ctx = NewContext("/v2/missing");
        ctx.Items["OriginalRequestPath"] = "/api/v2/missing";
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;

        bool handled = await AgentStatusProblemResponses.TryWriteAsync(ctx);

        handled.Should().BeTrue();
        JsonElement body = ReadJson(ctx);
        body.GetProperty("path").GetString().Should().Be("/api/v2/missing");
    }

    private static DefaultHttpContext NewContext(string path)
    {
        DefaultHttpContext ctx = new DefaultHttpContext();
        ctx.TraceIdentifier = "test-correlation";
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        return ctx;
    }

    private static JsonElement ReadJson(HttpContext ctx)
    {
        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        using JsonDocument document = JsonDocument.Parse(ctx.Response.Body);
        return document.RootElement.Clone();
    }
}
