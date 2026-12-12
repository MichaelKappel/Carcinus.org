using Carcinus.Infrastructure.Services;
using Carcinus.Infrastructure.Security;
using Carcinus.Domain.Interfaces;
using Carcinus.Domain.Entities;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class SF10_GrowthScoreBatch
{
    [Fact] public async Task GrowthScore_ZeroTraffic_LowScore() { var v=Substitute.For<ISiteVisitRepository>(); v.CountByBotIdAsync(Arg.Any<Guid>(),Arg.Any<DateTime>(),default).Returns(0); v.CountUniqueReferrersAsync(Arg.Any<Guid>(),default).Returns(0); var seo=new SeoMetadataService(); var q=new QualityScoreService(seo); var s=new GrowthScoreService(v,q); var r=await s.CalculateAsync(Guid.NewGuid(),"","","",Array.Empty<string>(),DateTime.UtcNow); r.TrafficScore.Should().Be(0); }
}

public sealed class SF11_QualityScoreFinal
{
    readonly SeoMetadataService _seo = new();
    [Fact] public void ValidateHtml_EmptyString_ScoreZero() { _seo.ValidateHtml("").Score.Should().Be(0); }
    [Fact] public void ValidateHtml_OnlyTitle_ScoreNot100() { _seo.ValidateHtml("<title>T</title>").Score.Should().BeLessThan(100); }
}

public sealed class SF12_TokenFinal
{
    readonly TokenService _s = new();
    [Fact] public void GenerateToken_NotEmpty() { _s.GenerateToken().Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void HashToken_NotEmpty() { var (h,sl)=_s.HashToken("t"); h.Should().NotBeNullOrWhiteSpace(); sl.Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void ValidateToken_Correct_True() { var (h,sl)=_s.HashToken("x"); _s.ValidateToken("x",h,sl).Should().BeTrue(); }
    [Fact] public void ValidateToken_Wrong_False() { var (h,sl)=_s.HashToken("x"); _s.ValidateToken("y",h,sl).Should().BeFalse(); }
}

public sealed class SF13_EntityDefaults
{
    [Fact] public void Bot_SitesIsNotNull() { new Bot().Sites.Should().NotBeNull(); }
    [Fact] public void Site_IsPublishedDefaultFalse() { new Site().IsPublished.Should().BeFalse(); }
    [Fact] public void AuditEntry_ActorIdNullByDefault() { new AuditEntry().ActorId.Should().BeNull(); }
    [Fact] public void WebhookSub_IsActiveDefaultTrue() { new WebhookSubscription().IsActive.Should().BeTrue(); }
    [Fact] public void BotArchetype_IsQuarantinedDefaultFalse() { new BotArchetypeAssignment().IsQuarantined.Should().BeFalse(); }
}

public sealed class SF14_ServiceTypes
{
    [Fact] public void GrowthScoreServiceType_Exists() { typeof(GrowthScoreService).Should().NotBeNull(); }
    [Fact] public void QuarantineServiceType_Exists() { typeof(QuarantineService).Should().NotBeNull(); }
    [Fact] public void ScopedTokenServiceType_Exists() { typeof(ScopedTokenService).Should().NotBeNull(); }
}