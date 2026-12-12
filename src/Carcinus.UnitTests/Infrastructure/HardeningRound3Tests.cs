using Carcinus.Infrastructure.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class R3_MiddlewareHardening
{
    readonly RequestDelegate next = Substitute.For<RequestDelegate>();
    readonly ILogger<ResponseCacheMiddleware> lR = Substitute.For<ILogger<ResponseCacheMiddleware>>();
    readonly ILogger<StructuredErrorResponseMiddleware> lS = Substitute.For<ILogger<StructuredErrorResponseMiddleware>>();
    readonly ILogger<CorrelationIdMiddleware> lC = Substitute.For<ILogger<CorrelationIdMiddleware>>();

    [Fact] public void CorrelationId_Creates() { new CorrelationIdMiddleware(next).Should().NotBeNull(); }
    [Fact] public void Csp_Creates() { new ContentSecurityPolicyMiddleware(next).Should().NotBeNull(); }
    [Fact] public void ResponseCache_Creates() { new ResponseCacheMiddleware(next, lR).Should().NotBeNull(); }
    [Fact] public void StructuredError_Creates() { new StructuredErrorResponseMiddleware(next, lS).Should().NotBeNull(); }
    [Fact] public void ResponseCache_AcceptsNullLogger() { new ResponseCacheMiddleware(next, null!).Should().NotBeNull(); }
}