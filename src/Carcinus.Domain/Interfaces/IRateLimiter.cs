namespace Carcinus.Domain.Interfaces;

public interface IRateLimiter
{
    bool IsAllowed(string key, int maxRequests, TimeSpan window);
    int GetCurrentCount(string key);
}
