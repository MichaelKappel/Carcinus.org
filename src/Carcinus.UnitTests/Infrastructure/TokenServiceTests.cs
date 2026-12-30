using Carcinus.Infrastructure.Security;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class TokenServiceTests
{
    private readonly TokenService _sut = new();

    [Theory]
    [InlineData(24, 32)]
    [InlineData(32, 43)]
    public void A_token_is_as_long_as_asked_and_fits_in_an_address(int bytes, int characters)
    {
        // Enough tokens that a character which needs escaping would appear in one of them.
        string[] tokens = Enumerable.Range(0, 200).Select(_ => _sut.GenerateToken(bytes)).ToArray();
        tokens.Should().OnlyContain(t => t.Length == characters && t.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_'));
        tokens.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Nothing_says_more_than_the_right_token()
    {
        (string hash, string salt) = _sut.HashToken("Token");
        _sut.ValidateToken("Token", hash, salt).Should().BeTrue();
        _sut.ValidateToken("token", hash, salt).Should().BeFalse("letters count");
        _sut.ValidateToken("", hash, salt).Should().BeFalse();
        _sut.ValidateToken("Token", hash, _sut.HashToken("Token").Salt).Should().BeFalse("the salt belongs to the hash");
    }

    [Fact]
    public void The_same_token_never_gives_the_same_hash()
    {
        (string Hash, string Salt) first = _sut.HashToken("t");
        (string Hash, string Salt) second = _sut.HashToken("t");
        first.Salt.Should().NotBe(second.Salt);
        first.Hash.Should().NotBe(second.Hash).And.NotContain("t\"");
        Convert.FromBase64String(first.Hash).Should().HaveCount(32);
        Convert.FromBase64String(first.Salt).Should().HaveCount(16);
    }
}
