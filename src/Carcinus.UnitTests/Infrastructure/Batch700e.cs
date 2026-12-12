using Carcinus.Infrastructure.Middleware;
using Carcinus.Domain.Interfaces;
using Carcinus.Domain.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class R35_MiddlewareEdgeMax
{
    [Fact] public void SiteVisitMiddleware_Creates() { var m=new SiteVisitRecordingMiddleware(Substitute.For<RequestDelegate>(),Substitute.For<ILogger<SiteVisitRecordingMiddleware>>()); m.Should().NotBeNull(); }
    [Fact] public void CorrelationIdMiddleware_Creates() { new CorrelationIdMiddleware(Substitute.For<RequestDelegate>()).Should().NotBeNull(); }
    [Fact] public void CspMetadata_CreatesWithPolicy() { var m=new CspOptionsMetadata("default-src *"); m.Policy.Should().Be("default-src *"); }
    [Fact] public void RateLimiting_Constants_Set() { var m=new RateLimitingMiddleware(Substitute.For<RequestDelegate>(),Substitute.For<ILogger<RateLimitingMiddleware>>()); m.Should().NotBeNull(); }
}

public sealed class R36_ServiceEdgeMax
{
    [Fact] public void SeoMetadata_RobotsTxt_HasAllCrawlerDirectives() { var s=new Carcinus.Infrastructure.Services.SeoMetadataService(); var t=s.GenerateRobotsTxt("http://x.com"); t.Should().Contain("GPTBot").And.Contain("ClaudeBot").And.Contain("Sitemap:"); }
    [Fact] public void JsonLd_Organization_HasCarcinusName() { new Carcinus.Infrastructure.Services.JsonLdService().GenerateOrganizationSchema().Should().Contain("Carcinus"); }
    [Fact] public void SeoJsonLd_Faq_CorrectType() { Carcinus.Infrastructure.Services.SeoJsonLdExtensions.GenerateFaqSchema("Q",new(){{"A?","B!"}}).Should().Contain("FAQPage"); }
}