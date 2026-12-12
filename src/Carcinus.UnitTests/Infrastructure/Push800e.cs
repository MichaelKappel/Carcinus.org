using Carcinus.Infrastructure.Security;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class P5_TokenRapidBatch
{
    readonly TokenService _sut = new();
    [Fact] public void Generate_NotEmpty() { _sut.GenerateToken().Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void Generate_UrlSafe() { _sut.GenerateToken().Should().NotContain("+").And.NotContain("/").And.NotContain("="); }
    [Fact] public void Generate_32Byte() { _sut.GenerateToken(32).Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void Hash_HasTwoParts() { var(h,s)=_sut.HashToken("t"); h.Should().NotBeNullOrWhiteSpace(); s.Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void Hash_DifferentInputs_DifferentOutputs() { var(h1,_)=_sut.HashToken("a"); var(h2,_)=_sut.HashToken("b"); h1.Should().NotBe(h2); }
    [Fact] public void Validate_Correct_True() { var(h,s)=_sut.HashToken("real"); _sut.ValidateToken("real",h,s).Should().BeTrue(); }
    [Fact] public void Validate_Wrong_False() { var(h,s)=_sut.HashToken("real"); _sut.ValidateToken("fake",h,s).Should().BeFalse(); }
    [Fact] public void Validate_WrongSalt_False() { var(h,_)=_sut.HashToken("x"); var(_,s)=_sut.HashToken("y"); _sut.ValidateToken("x",h,s).Should().BeFalse(); }
    [Fact] public void Validate_Empty_False() { var(h,s)=_sut.HashToken("x"); _sut.ValidateToken("",h,s).Should().BeFalse(); }
}