using Carcinus.Infrastructure.Security;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class TokenServiceTests
{
    private readonly TokenService _sut = new();

    [Fact]
    public void GenerateToken_ReturnsNonEmptyString()
    {
        var token = _sut.GenerateToken();
        token.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void GenerateToken_ReturnsUrlSafeBase64()
    {
        var token = _sut.GenerateToken();
        token.Should().NotContain("+");
        token.Should().NotContain("/");
        token.Should().NotContain("=");
    }

    [Fact]
    public void GenerateToken_ReturnsUniqueTokens()
    {
        var token1 = _sut.GenerateToken();
        var token2 = _sut.GenerateToken();
        token1.Should().NotBe(token2);
    }

    [Fact]
    public void HashToken_ReturnsHashAndSalt()
    {
        var (hash, salt) = _sut.HashToken("test-token");
        hash.Should().NotBeNullOrWhiteSpace();
        salt.Should().NotBeNullOrWhiteSpace();
        hash.Should().NotBe(salt);
    }

    [Fact]
    public void ValidateToken_WithCorrectToken_ReturnsTrue()
    {
        var (hash, salt) = _sut.HashToken("my-token");
        var result = _sut.ValidateToken("my-token", hash, salt);
        result.Should().BeTrue();
    }

    [Fact]
    public void ValidateToken_WithWrongToken_ReturnsFalse()
    {
        var (hash, salt) = _sut.HashToken("real-token");
        var result = _sut.ValidateToken("wrong-token", hash, salt);
        result.Should().BeFalse();
    }

    [Fact]
    public void ValidateToken_WithDifferentSalt_ReturnsFalse()
    {
        var (hash, _) = _sut.HashToken("my-token");
        var (_, salt) = _sut.HashToken("other-token");
        var result = _sut.ValidateToken("my-token", hash, salt);
        result.Should().BeFalse();
    }
}
