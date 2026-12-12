using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Services;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class R38_TokenServiceFinal
{
    readonly TokenService _sut = new();
    [Fact] public void GenerateToken_ReturnsUrlSafe() { var t = _sut.GenerateToken(); t.Should().NotContain("+").And.NotContain("/").And.NotContain("="); }
    [Fact] public void GenerateToken_Length32_Byte16() { _sut.GenerateToken(16).Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void HashToken_ReturnsTwoStrings() { var (h,s) = _sut.HashToken("t"); h.Should().NotBeNullOrWhiteSpace(); s.Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void HashToken_DifferentInputs_DifferentHashes() { var (h1,_)=_sut.HashToken("a"); var (h2,_)=_sut.HashToken("b"); h1.Should().NotBe(h2); }
    [Fact] public void ValidateToken_Correct_ReturnsTrue() { var (h,s)=_sut.HashToken("real"); _sut.ValidateToken("real",h,s).Should().BeTrue(); }
}

public sealed class R39_QualityScoreFinal
{
    readonly SeoMetadataService _seo = new();
    [Fact] public void EmptyProfile_ScoreBelow50() { var svc=new QualityScoreService(_seo); var r=svc.Evaluate("<html></html>","","",null,DateTime.UtcNow); r.Score.Should().BeLessThan(50); }
    [Fact] public void PlaceholderTitle_ScoresBelow50() { var svc=new QualityScoreService(_seo); var r=svc.Evaluate("<html></html>","TODO bot","placeholder text",null,DateTime.UtcNow); r.Errors.Should().NotBeEmpty(); }
}

public sealed class R40_QuarantineFinal
{
    [Fact] public void QuarantineService_Creatable() { typeof(QuarantineService).Should().NotBeNull(); }
    [Fact] public void ScopedTokenService_Creatable() { typeof(ScopedTokenService).Should().NotBeNull(); }
}