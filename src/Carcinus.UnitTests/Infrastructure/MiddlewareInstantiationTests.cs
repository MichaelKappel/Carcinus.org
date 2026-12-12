using Carcinus.Infrastructure.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class MiddlewareInstantiationTests
{
    [Fact] public void CorrelationId_Creates() { var m = new CorrelationIdMiddleware(Substitute.For<RequestDelegate>()); m.Should().NotBeNull(); }
    [Fact] public void Csp_Creates() { var m = new ContentSecurityPolicyMiddleware(Substitute.For<RequestDelegate>()); m.Should().NotBeNull(); }
    [Fact] public void ResponseCache_Creates() { var m = new ResponseCacheMiddleware(Substitute.For<RequestDelegate>(), Substitute.For<ILogger<ResponseCacheMiddleware>>()); m.Should().NotBeNull(); }
}