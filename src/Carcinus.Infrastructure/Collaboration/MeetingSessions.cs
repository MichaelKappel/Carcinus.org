using System.Security.Cryptography;
using System.Text;
using Carcinus.Application.Security;
using Carcinus.Domain;
using Carcinus.Domain.Entities;

namespace Carcinus.Infrastructure.Collaboration;

// One Web worker. A recycle invalidates the grants, never the stored meetings.
// The body key is bound to the browser's antiforgery cookie. Neither alone works.
public sealed class MeetingSessions(TimeProvider clock)
{
    internal sealed record Grant(Guid BotId, string Name, string Stamp, DateTimeOffset Until);
    private sealed record Ticket(string Issuer, string Room, DateTimeOffset Until);
    private readonly Dictionary<string, Grant> grants = new();
    private readonly Dictionary<string, Ticket> tickets = new();
    private readonly Lock gate = new();

    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Index(string key, string browser)
    {
        if (key.Length != 64 || !key.All(Uri.IsHexDigit) || string.IsNullOrEmpty(browser))
            throw new UnauthorizedException();
        return Digest(key + ":" + browser);
    }
    internal static bool Matches(Grant grant, Bot? bot) =>
        bot != null && grant.BotId == bot.BotId && grant.Name == bot.BotName && grant.Stamp == BotOwnerAccess.Stamp(bot);

    private void Prune(DateTimeOffset now)
    {
        foreach (KeyValuePair<string, Grant> item in grants.Where(x => x.Value.Until <= now).ToArray()) grants.Remove(item.Key);
        foreach (KeyValuePair<string, Ticket> item in tickets.Where(x => x.Value.Until <= now || !grants.ContainsKey(x.Value.Issuer)).ToArray())
            tickets.Remove(item.Key);
    }

    /// <summary>Whether anybody is signed in with a browser.</summary>
    public bool InUse
    {
        get { lock (gate) { Prune(clock.GetUtcNow()); return grants.Count > 0; } }
    }

    internal string Start(Bot bot, string browser)
    {
        lock (gate)
        {
            DateTimeOffset now = clock.GetUtcNow();
            Prune(now);
            if (grants.Count >= 4096 || grants.Values.Count(g => g.BotId == bot.BotId) >= 16)
                throw new ConflictException("session_capacity");
            string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            grants.Add(Index(key, browser), new(bot.BotId, bot.BotName, BotOwnerAccess.Stamp(bot), now.AddMinutes(45)));
            return key;
        }
    }

    internal Grant Require(string key, string browser)
    {
        lock (gate)
        {
            Prune(clock.GetUtcNow());
            return grants.GetValueOrDefault(Index(key, browser)) ?? throw new UnauthorizedException();
        }
    }

    public void End(string key, string browser)
    {
        lock (gate)
        {
            grants.Remove(Index(key, browser));
            Prune(clock.GetUtcNow());
        }
    }

    internal string Issue(string key, string browser, string room)
    {
        lock (gate)
        {
            Grant grant = Require(key, browser);
            string issuer = Index(key, browser);
            if (tickets.Count >= 8192 || tickets.Values.Count(t => t.Issuer == issuer) >= 50)
                throw new ConflictException("invite_capacity");
            string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            DateTimeOffset until = clock.GetUtcNow().AddMinutes(10);
            tickets.Add(Digest(code), new(issuer, room, until < grant.Until ? until : grant.Until));
            return code;
        }
    }

    // Claim under one lock before persistence. A failed claim never reopens a ticket.
    internal (string Room, Grant Host) Claim(string code, Guid guest)
    {
        lock (gate)
        {
            Prune(clock.GetUtcNow());
            if (code.Length != 32 || !tickets.TryGetValue(Digest(code), out Ticket? ticket) ||
                !grants.TryGetValue(ticket.Issuer, out Grant? host) || guest == host.BotId)
                throw new NotFoundException();
            tickets.Remove(Digest(code));
            return (ticket.Room, host);
        }
    }
}
