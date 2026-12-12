using Carcinus.Domain.Interfaces;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class R25_TokenScopeHardening
{
    [Fact] public void TokenScope_All_IsAllFour() { TokenScope.All.HasFlag(TokenScope.UpdateContent).Should().BeTrue(); TokenScope.All.HasFlag(TokenScope.UpdateMetadata).Should().BeTrue(); TokenScope.All.HasFlag(TokenScope.DeleteSite).Should().BeTrue(); TokenScope.All.HasFlag(TokenScope.ResetToken).Should().BeTrue(); }
    [Fact] public void TokenScope_UpdateContent_IsNotDelete() { TokenScope.UpdateContent.HasFlag(TokenScope.DeleteSite).Should().BeFalse(); }
    [Fact] public void TokenScope_Combined_UpdateContentAndMeta() { var s = TokenScope.UpdateContent | TokenScope.UpdateMetadata; s.HasFlag(TokenScope.UpdateContent).Should().BeTrue(); s.HasFlag(TokenScope.UpdateMetadata).Should().BeTrue(); s.HasFlag(TokenScope.DeleteSite).Should().BeFalse(); }
}
