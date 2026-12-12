using Carcinus.Infrastructure.RateLimiting;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class RateLimiterEdgeTests : IDisposable
{
    private readonly InMemoryRateLimiter _sut = new();

    [Fact] public void IsAllowed_SameKeyDifferentMax_Independent() { _sut.IsAllowed("k", 1, TimeSpan.FromMinutes(1)).Should().BeTrue(); _sut.IsAllowed("k", 1, TimeSpan.FromMinutes(1)).Should().BeFalse(); }
    [Fact] public void IsAllowed_KeyAfterExpiry_Allowed() { _sut.IsAllowed("exp", 1, TimeSpan.FromMilliseconds(1)).Should().BeTrue(); System.Threading.Thread.Sleep(5); _sut.IsAllowed("exp", 1, TimeSpan.FromMilliseconds(1)).Should().BeTrue(); }
    [Fact] public void GetCurrentCount_NewKey_ReturnsZero() { _sut.GetCurrentCount("none").Should().Be(0); }
    [Fact] public void GetCurrentCount_AfterUse_ReturnsCorrect() { _sut.IsAllowed("cnt", 10, TimeSpan.FromMinutes(1)); _sut.IsAllowed("cnt", 10, TimeSpan.FromMinutes(1)); _sut.GetCurrentCount("cnt").Should().Be(2); }
    [Fact] public void DifferentWindows_ArentShared() { _sut.IsAllowed("w1", 5, TimeSpan.FromSeconds(10)).Should().BeTrue(); _sut.IsAllowed("w2", 5, TimeSpan.FromMinutes(10)).Should().BeTrue(); }

    public void Dispose() => _sut.Dispose();
}