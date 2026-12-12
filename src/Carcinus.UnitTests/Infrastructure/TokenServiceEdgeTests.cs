using Carcinus.Infrastructure.Security;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class TokenServiceEdgeTests
{
    private readonly TokenService _sut = new();

    [Fact] public void GenerateToken_CustomLength() { _sut.GenerateToken(16).Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void HashToken_DifferentInputs_DifferentOutputs() { var (h1, s1) = _sut.HashToken("a"); var (h2, s2) = _sut.HashToken("b"); h1.Should().NotBe(h2); }
    [Fact] public void HashToken_SaltIsUnique() { var (_, s1) = _sut.HashToken("t"); var (_, s2) = _sut.HashToken("t"); s1.Should().NotBe(s2); }
    [Fact] public void ValidateToken_WrongSalt_ReturnsFalse() { var (h, _) = _sut.HashToken("t"); var (_, s) = _sut.HashToken("x"); _sut.ValidateToken("t", h, s).Should().BeFalse(); }
    [Fact] public void GenerateToken_DefaultLength() { _sut.GenerateToken().Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void GenerateToken_UrlSafe() { var t = _sut.GenerateToken(); t.Should().NotContain("+"); t.Should().NotContain("/"); t.Should().NotContain("="); }
}