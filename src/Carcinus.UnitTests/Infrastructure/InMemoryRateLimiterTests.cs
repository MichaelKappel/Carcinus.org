using Carcinus.Infrastructure.RateLimiting;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class InMemoryRateLimiterTests : IDisposable
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private readonly InMemoryRateLimiter _sut = new();

    [Fact]
    public void The_limit_is_the_last_request_that_passes_and_each_caller_has_its_own()
    {
        Enumerable.Range(0, 5).Select(_ => _sut.IsAllowed("a", 5, Minute)).Should().OnlyContain(allowed => allowed);
        _sut.IsAllowed("a", 5, Minute).Should().BeFalse();
        _sut.IsAllowed("b", 5, Minute).Should().BeTrue();
    }

    [Fact]
    public void Only_requests_that_passed_are_counted()
    {
        _sut.GetCurrentCount("a").Should().Be(0);
        for (int i = 0; i < 4; i++) _sut.IsAllowed("a", 3, Minute);
        _sut.GetCurrentCount("a").Should().Be(3);
    }

    [Fact]
    public async Task A_caller_may_go_on_when_its_time_is_over()
    {
        TimeSpan window = TimeSpan.FromMilliseconds(40);
        _sut.IsAllowed("a", 1, window).Should().BeTrue();
        _sut.IsAllowed("a", 1, window).Should().BeFalse();
        await Task.Delay(120);
        _sut.IsAllowed("a", 1, window).Should().BeTrue();
    }

    [Fact]
    public async Task Cleaning_up_forgets_callers_that_stopped_calling_and_keeps_active_ones()
    {
        _sut.IsAllowed("gone", 5, TimeSpan.FromMilliseconds(20));
        _sut.IsAllowed("active", 5, Minute);
        await Task.Delay(100);
        _sut.Cleanup();
        _sut.TrackedKeys.Should().Be(1);
        _sut.GetCurrentCount("active").Should().Be(1);
    }

    public void Dispose() => _sut.Dispose();
}
