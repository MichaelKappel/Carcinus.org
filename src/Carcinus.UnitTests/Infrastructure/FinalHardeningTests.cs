using Carcinus.Domain.Interfaces;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class ScopedTokenServiceTests
{
    private readonly Carcinus.Infrastructure.Security.TokenService _tS = new();
    private readonly Carcinus.Infrastructure.Security.ScopedTokenService _sS = new();

    [Fact] public void HasScope_ValidToken_AllScope_ReturnsTrue() { var (h,s) = _tS.HashToken("t"); _sS.HasScope("t",h,s,TokenScope.All).Should().BeTrue(); }

    [Fact] public void HasScope_InvalidToken_ReturnsFalse() { var (h,s) = _tS.HashToken("real"); _sS.HasScope("fake",h,s,TokenScope.UpdateContent).Should().BeFalse(); }

    [Fact] public void HasScope_ValidToken_SingleScope_ReturnsTrue() { var (h,s) = _tS.HashToken("t"); _sS.HasScope("t",h,s,TokenScope.UpdateContent).Should().BeTrue(); }

    [Fact] public void TokenScope_All_CoversEverything() { TokenScope scope = TokenScope.All; scope.HasFlag(TokenScope.UpdateContent).Should().BeTrue(); scope.HasFlag(TokenScope.DeleteSite).Should().BeTrue(); scope.HasFlag(TokenScope.ResetToken).Should().BeTrue(); }
}