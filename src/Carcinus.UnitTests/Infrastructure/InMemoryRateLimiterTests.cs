using Carcinus.Infrastructure.RateLimiting;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class InMemoryRateLimiterTests : IDisposable
{
    private readonly InMemoryRateLimiter _sut = new();

    [Fact]
    public void IsAllowed_FirstRequest_ReturnsTrue()
    {
        var result = _sut.IsAllowed("test-key", 5, TimeSpan.FromMinutes(1));
        result.Should().BeTrue();
    }

    [Fact]
    public void IsAllowed_WithinLimit_ReturnsTrue()
    {
        for (int i = 0; i < 4; i++)
            _sut.IsAllowed("test-key", 5, TimeSpan.FromMinutes(1));

        var result = _sut.IsAllowed("test-key", 5, TimeSpan.FromMinutes(1));
        result.Should().BeTrue();
    }

    [Fact]
    public void IsAllowed_ExceedsLimit_ReturnsFalse()
    {
        for (int i = 0; i < 5; i++)
            _sut.IsAllowed("test-key", 5, TimeSpan.FromMinutes(1));

        var result = _sut.IsAllowed("test-key", 5, TimeSpan.FromMinutes(1));
        result.Should().BeFalse();
    }

    [Fact]
    public void IsAllowed_DifferentKeys_AreIndependent()
    {
        for (int i = 0; i < 5; i++)
            _sut.IsAllowed("key-a", 5, TimeSpan.FromMinutes(1));

        var result = _sut.IsAllowed("key-b", 5, TimeSpan.FromMinutes(1));
        result.Should().BeTrue();
    }

    [Fact]
    public void GetCurrentCount_ReturnsZeroForNewKey()
    {
        var count = _sut.GetCurrentCount("nonexistent");
        count.Should().Be(0);
    }

    [Fact]
    public void GetCurrentCount_ReturnsCorrectCount()
    {
        _sut.IsAllowed("count-key", 10, TimeSpan.FromMinutes(1));
        _sut.IsAllowed("count-key", 10, TimeSpan.FromMinutes(1));
        _sut.IsAllowed("count-key", 10, TimeSpan.FromMinutes(1));

        var count = _sut.GetCurrentCount("count-key");
        count.Should().Be(3);
    }

    [Fact]
    public async Task Cleanup_ForgetsCallersThatStoppedCalling_AndKeepsActiveOnes()
    {
        _sut.IsAllowed("gone", 5, TimeSpan.FromMilliseconds(20));
        _sut.IsAllowed("active", 5, TimeSpan.FromMinutes(1));
        await Task.Delay(100);
        _sut.Cleanup();
        _sut.TrackedKeys.Should().Be(1);
        _sut.GetCurrentCount("active").Should().Be(1);
    }

    public void Dispose() => _sut.Dispose();
}
