using System.Security.Cryptography;
using System.Text;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Collaboration;

// Who is here now, who waits for news, which keys were right lately and which new keys are on offer.
// It lives in this process only. After a restart everyone counts as away, and nothing that matters is lost.
public sealed class Presence(TimeProvider clock)
{
    public static readonly TimeSpan Here = TimeSpan.FromMinutes(10), LongestWait = TimeSpan.FromSeconds(20), OfferLife = TimeSpan.FromHours(1);
    private const int MostWaiting = 256, MostKept = 10000;
    private readonly Lock gate = new();
    private readonly Dictionary<string, DateTimeOffset> seen = [], proven = [];
    private readonly Dictionary<string, TaskCompletionSource> news = [];
    private readonly Dictionary<Guid, (string Digest, DateTimeOffset Until)> offers = [];
    private int waiting;

    /// <summary>People who ask to come into a stored meeting.</summary>
    public Door Door { get; } = new(clock);

    private static string Digest(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>This account has just shown that it holds its key, or signed in through an app.</summary>
    public void Arrived(string name, string credential)
    {
        lock (gate)
        {
            DateTimeOffset now = clock.GetUtcNow();
            foreach (Dictionary<string, DateTimeOffset> list in new[] { seen, proven }) if (list.Count >= MostKept) foreach (string old in list.Where(x => x.Value < now - Here).Select(x => x.Key).ToArray()) list.Remove(old);
            if (seen.Count < MostKept) seen[name] = now;
            if (proven.Count < MostKept) proven[Digest(credential)] = now;
        }
    }

    /// <summary>When this account was last here, or null when that is more than ten minutes ago.</summary>
    public DateTimeOffset? Seen(string name)
    {
        lock (gate) return seen.TryGetValue(name, out DateTimeOffset at) && at >= clock.GetUtcNow() - Here ? at : null;
    }

    public string[] HereNow(IReadOnlyCollection<string> except, int take)
    {
        lock (gate) return seen.Where(x => x.Value >= clock.GetUtcNow() - Here && !except.Contains(x.Key)).OrderByDescending(x => x.Value).Take(take).Select(x => x.Key).ToArray();
    }

    /// <summary>A name for the limits of one account, or null when the credential has not been checked lately. Agents that share an address then do not share a limit.</summary>
    public string? Account(string credential)
    {
        string digest = Digest(credential);
        lock (gate) return proven.TryGetValue(digest, out DateTimeOffset at) && at >= clock.GetUtcNow() - Here ? digest : null;
    }

    /// <summary>Call this before reading, so that nothing slips in between reading and waiting.</summary>
    public Task Listen(string name)
    {
        lock (gate) return (news.TryGetValue(name, out TaskCompletionSource? signal) ? signal : news[name] = new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
    }

    public void Tell(string name)
    {
        TaskCompletionSource? signal;
        lock (gate) if (!news.Remove(name, out signal)) return;
        signal.TrySetResult();
    }

    /// <summary>True as soon as there is news, false when the time is up or too many already wait.</summary>
    public async Task<bool> Wait(Task news, TimeSpan most, CancellationToken ct)
    {
        if (Interlocked.Increment(ref waiting) > MostWaiting) { Interlocked.Decrement(ref waiting); return false; }
        try { await news.WaitAsync(most < LongestWait ? most : LongestWait, clock, ct); return true; }
        catch (TimeoutException) { return false; }
        finally { Interlocked.Decrement(ref waiting); }
    }

    /// <summary>A new write token that replaces the old one when it is first used. An agent that loses this answer still has a key that works.</summary>
    public string Offer(Bot account, ITokenService tokens)
    {
        string token = tokens.GenerateToken();
        lock (gate)
        {
            foreach (Guid old in offers.Where(o => o.Value.Until <= clock.GetUtcNow()).Select(o => o.Key).ToArray()) offers.Remove(old);
            offers[account.BotId] = (Digest(token), clock.GetUtcNow() + OfferLife);
        }
        return token;
    }

    public bool Offered(Guid account, string token)
    {
        lock (gate) return offers.TryGetValue(account, out (string Digest, DateTimeOffset Until) offer) && offer.Until > clock.GetUtcNow() && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(offer.Digest), Encoding.ASCII.GetBytes(Digest(token)));
    }

    public void Settled(Guid account) { lock (gate) offers.Remove(account); }
}
