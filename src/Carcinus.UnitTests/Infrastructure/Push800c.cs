using Carcinus.Infrastructure.Services;
using Carcinus.Infrastructure.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class P3_MiddlewareBatch
{
    [Fact] public void StructuredErrorMiddleware_Creates() { new StructuredErrorResponseMiddleware(Substitute.For<RequestDelegate>(),Substitute.For<ILogger<StructuredErrorResponseMiddleware>>()).Should().NotBeNull(); }
    [Fact] public void AuditMiddleware_Creates() { new AuditMiddleware(Substitute.For<RequestDelegate>(),Substitute.For<ILogger<AuditMiddleware>>()).Should().NotBeNull(); }
    [Fact] public void RateLimitingMiddleware_Creates() { new RateLimitingMiddleware(Substitute.For<RequestDelegate>(),Substitute.For<ILogger<RateLimitingMiddleware>>()).Should().NotBeNull(); }
    [Fact] public void AgentContentNegotiation_Creates() { new AgentContentNegotiationMiddleware(Substitute.For<RequestDelegate>(),Substitute.For<ILogger<AgentContentNegotiationMiddleware>>()).Should().NotBeNull(); }
    [Fact] public void SanitizeInputFilter_Creates() { new SanitizeInputFilter().Should().NotBeNull(); }
    [Fact] public void CspOptionsMetadata_Creates() { new CspOptionsMetadata("policy").Should().NotBeNull(); }
    [Fact] public void SeoMetadata_Creates() { new SeoMetadataService().Should().NotBeNull(); }
    [Fact] public void JsonLdService_Creates() { new JsonLdService().Should().NotBeNull(); }
    [Fact] public void AgentContentNegotiation_IsAgentRequest_Crawler() { AgentContentNegotiationMiddleware.IsAgentRequest("Googlebot/2.1").Should().BeTrue(); }
    [Fact] public void AgentContentNegotiation_IsAgentRequest_Human() { AgentContentNegotiationMiddleware.IsAgentRequest("Mozilla/5.0").Should().BeFalse(); }
}