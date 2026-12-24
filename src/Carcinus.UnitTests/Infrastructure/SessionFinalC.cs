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
}

public sealed class SF6_QuarantineFinalHardening
{
}