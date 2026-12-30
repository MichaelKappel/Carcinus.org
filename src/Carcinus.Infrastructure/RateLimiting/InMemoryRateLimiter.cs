using System.Collections.Concurrent;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.RateLimiting;

internal sealed class InMemoryRateLimiter : IRateLimiter, IDisposable
{
    private readonly ConcurrentDictionary<string, RateLimitBucket> _buckets = new();
    private readonly TimeSpan _cleanupInterval = TimeSpan.FromMinutes(5);
    private readonly Timer _cleanupTimer;

    public InMemoryRateLimiter()
    {
        _cleanupTimer = new Timer(_ => Cleanup(), null, _cleanupInterval, _cleanupInterval);
    }

    public bool IsAllowed(string key, int maxRequests, TimeSpan window)
    {
        RateLimitBucket bucket = _buckets.GetOrAdd(key, _ => new RateLimitBucket(window));
        return bucket.TryConsume(maxRequests);
    }

    public int GetCurrentCount(string key)
    {
        if (_buckets.TryGetValue(key, out RateLimitBucket? bucket))
            return bucket.CurrentCount;
        return 0;
    }

    internal int TrackedKeys => _buckets.Count;

    internal void Cleanup()
    {
        DateTime now = DateTime.UtcNow;
        foreach (KeyValuePair<string, RateLimitBucket> kvp in _buckets)
        {
            if (kvp.Value.IsExpired(now))
                _buckets.TryRemove(kvp.Key, out _);
        }
    }

    public void Dispose() => _cleanupTimer.Dispose();

    private sealed class RateLimitBucket
    {
        private readonly Lock _lock = new();
        private readonly TimeSpan _window;
        private readonly Queue<DateTime> _timestamps = new();
        private DateTime _windowStart;

        public RateLimitBucket(TimeSpan window)
        {
            _window = window;
            _windowStart = DateTime.UtcNow;
        }

        public int CurrentCount
        {
            get
            {
                lock (_lock)
                {
                    Trim();
                    return _timestamps.Count;
                }
            }
        }

        public bool TryConsume(int maxRequests)
        {
            lock (_lock)
            {
                Trim();
                if (_timestamps.Count >= maxRequests)
                    return false;
                _timestamps.Enqueue(DateTime.UtcNow);
                return true;
            }
        }

        public bool IsExpired(DateTime now)
        {
            lock (_lock)
            {
                // Without this, an address that never returns would be kept until the next restart.
                Trim();
                return _timestamps.Count == 0 && (now - _windowStart) > _window;
            }
        }

        private void Trim()
        {
            DateTime cutoff = DateTime.UtcNow - _window;
            while (_timestamps.Count > 0 && _timestamps.Peek() < cutoff)
                _timestamps.Dequeue();
        }
    }
}
