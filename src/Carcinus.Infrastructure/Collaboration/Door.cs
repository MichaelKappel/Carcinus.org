using System.Globalization;
using System.Security.Cryptography;

namespace Carcinus.Infrastructure.Collaboration;

/// <summary>A browser that stands at the door with a link. <paramref name="Seat"/> is what it may sit on once it is confirmed.</summary>
public sealed record Caller(string Seat, string Name, string Digits, DateTimeOffset Until);

// A link can be passed on, so it does not show who holds it. Whoever opens one is shown six digits and tells them to the agent that gave
// the link, in the conversation in which it was given. Nobody else can speak there. When that agent repeats the digits here, this one
// browser comes in, and the link alone opens nothing any more. All of it lives in this process. After a restart people ask again.
public sealed class Door(TimeProvider clock)
{
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(15);
    private const int MostAtOnce = 5;
    private readonly Lock gate = new();
    private readonly Dictionary<string, List<Caller>> callers = [];

    private List<Caller> At(string link)
    {
        if (!callers.TryGetValue(link, out List<Caller>? list)) return [];
        list.RemoveAll(c => c.Until <= clock.GetUtcNow());
        if (list.Count == 0) callers.Remove(link);
        return list;
    }

    /// <summary>Six digits for this browser. Asking again keeps them and changes the name. Null when too many ask with one link, which shows that it went astray.</summary>
    public Caller? Knock(string link, string seat, string name)
    {
        lock (gate)
        {
            // Links whose people never came back leave nothing behind.
            foreach (string old in callers.Keys.ToArray()) At(old);
            List<Caller> list = At(link);
            int i = list.FindIndex(c => c.Seat == seat);
            if (i >= 0) return list[i] = list[i] with { Name = name };
            if (list.Count >= MostAtOnce) return null;
            string digits;
            do digits = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture); while (list.Any(c => c.Digits == digits));
            Caller caller = new Caller(seat, name, digits, clock.GetUtcNow() + Patience);
            list.Add(caller);
            callers[link] = list;
            return caller;
        }
    }

    public Caller? Find(string link, string seat)
    {
        lock (gate) return At(link).Find(c => c.Seat == seat);
    }

    /// <summary>Whether anybody asks to come in anywhere.</summary>
    public bool InUse
    {
        get { lock (gate) return callers.Keys.ToArray().Any(link => At(link).Count > 0); }
    }

    public bool Anyone(string link)
    {
        lock (gate) return At(link).Count > 0;
    }

    /// <summary>The browser that shows these digits. It comes in, and everyone else who holds the link goes away.</summary>
    public Caller? Confirm(string link, string digits)
    {
        lock (gate)
        {
            Caller? caller = At(link).Find(c => c.Digits == digits);
            if (caller != null) callers.Remove(link);
            return caller;
        }
    }

    /// <summary>Six digits as an agent passes them on: "482 913", "482-913" or "The digits are 482913."</summary>
    public static string? Digits(string? text) => text is { Length: <= 200 } && string.Concat(text.Where(char.IsAsciiDigit)) is { Length: 6 } digits ? digits : null;
}
