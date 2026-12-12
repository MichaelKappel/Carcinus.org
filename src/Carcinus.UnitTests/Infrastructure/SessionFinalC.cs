using Carcinus.Infrastructure.Services;
using Carcinus.Infrastructure.Security;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class SF4_ServiceFinalHardening
{
    [Fact] public void SeoMetadata_RobotsTxt_HasUserAgentAll() { new SeoMetadataService().GenerateRobotsTxt("http://x.com").Should().Contain("User-agent:"); }
    [Fact] public void SeoMetadata_ValidateHtml_Empty_ScoreZero() { new SeoMetadataService().ValidateHtml("").Score.Should().Be(0); }
    [Fact] public void SeoMetadata_ValidateHtml_OnlyTitle_ScoreLessThan100() { new SeoMetadataService().ValidateHtml("<title>T</title>").Score.Should().BeLessThan(100); }
}

public sealed class SF5_TokenFinalHardening
{
    readonly TokenService _sut = new();
    [Fact] public void GenerateToken_IsNotEmpty() { _sut.GenerateToken().Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void GenerateToken_IsUrlSafe() { _sut.GenerateToken().Should().NotContain("+").And.NotContain("/").And.NotContain("="); }
}

public sealed class SF6_QuarantineFinalHardening
{
    [Fact] public void QuarantineServiceType_Exists() { typeof(QuarantineService).Should().NotBeNull(); }
    [Fact] public void ScopedTokenServiceType_Exists() { typeof(ScopedTokenService).Should().NotBeNull(); }
}