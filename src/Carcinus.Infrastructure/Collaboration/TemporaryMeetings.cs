using System.Security.Cryptography;
using System.Text;

namespace Carcinus.Infrastructure.Collaboration;

public sealed record TemporaryRequest(Guid Id, string Alias);
public sealed record TemporaryMessage(int Number, string Alias, string Text);
public sealed record TemporaryChoice(Guid Id, string Alias, string Text, int? Votes);
public sealed record TemporaryView(string Alias, DateTimeOffset Until, bool Host, bool Pending, bool Closed,
    int Revision, string[] Members, TemporaryRequest[] Requests, TemporaryMessage[] Messages,
    TemporaryChoice[] Choices, bool Voting, bool Voted, int Cast, int Electorate, string? Result);

// Distinct from registered meetings. No bot identity, SQL write, public listing or external delivery.
// The browser-bound, random, single-room capability is the only authority, never a display name.
public sealed class TemporaryMeetings : IDisposable
{
    public const int MaxSeats = 3;
    public const int MaxMessages = 60;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(45);
    public static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(15);
    private readonly TimeProvider clock;
    private readonly ITimer timer;
    private readonly object gate = new();
    private readonly Dictionary<string, Room> rooms = new();
    private readonly Dictionary<string, Seat> seats = new();

    private sealed class Room(string name, DateTimeOffset until, string creator)
    {
        public readonly string Name = name;
        public readonly string Creator = creator;
        public readonly DateTimeOffset Until = until;
        public readonly List<Seat> Roster = [];
        public readonly List<(Guid Id, Guid Author, TemporaryMessage Line)> Lines = [];
        public readonly Dictionary<Guid, string> Options = [];
        public readonly Dictionary<Guid, string> Departed = [];
        public readonly Dictionary<Guid, Guid> Ballots = [];
        public int Eligible, Revision;
        public bool Closed;
        public TaskCompletionSource Changed = Signal();
        public void Touch()
        {
            Revision++;
            Changed.TrySetResult();
            Changed = Signal();
        }
    }

    private sealed class Seat(Room room, string alias, string index, bool host)
    {
        public readonly Room Room = room;
        public readonly string Alias = alias;
        public readonly Guid Id = Guid.NewGuid();
        public readonly string Index = index;
        public readonly bool Host = host;
        public bool Active = host;
        public bool Waiting;
        public readonly TaskCompletionSource Admitted = Signal();
    }

    public TemporaryMeetings(TimeProvider clock)
    {
        this.clock = clock;
        timer = clock.CreateTimer(_ => { lock (gate) Prune(); }, null,
            TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    public void Dispose() => timer.Dispose();
    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string Index(string key, string browser)
    {
        if (string.IsNullOrEmpty(browser) || key.Length != 64 || !key.All(Uri.IsHexDigit))
            throw new UnauthorizedAccessException();
        return Digest(key + ":" + browser);
    }

    private void Revoke(Seat seat)
    {
        seats.Remove(seat.Index);
        seat.Admitted.TrySetResult();
        seat.Room.Roster.Remove(seat);
    }

    private void Erase(Room room)
    {
        rooms.Remove(room.Name);
        foreach (var seat in room.Roster.ToArray()) Revoke(seat);
        room.Touch();
    }

    private void Prune()
    {
        var now = clock.GetUtcNow();
        foreach (var room in rooms.Values.Where(r => r.Until <= now).ToArray()) Erase(room);
    }

    private Seat Require(string key, string browser)
    {
        var seat = seats.GetValueOrDefault(Index(key, browser)) ?? throw new UnauthorizedAccessException();
        if (seat.Room.Until <= clock.GetUtcNow())
        {
            Erase(seat.Room);
            throw new UnauthorizedAccessException();
        }
        return seat;
    }

    private static bool ValidName(string name) => name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
        && name.Length > 0 && name[0] != '-' && name[^1] != '-';

    public (string Key, TemporaryView View) Enter(string browser, string team, string alias, bool host)
    {
        if (team.Length is < 6 or > 64 || alias.Length is < 1 or > 24 || !ValidName(team) || !ValidName(alias))
            throw new ArgumentException();
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var index = Index(key, browser);
        var name = Digest(team.ToLowerInvariant());
        lock (gate)
        {
            Prune();
            Room room;
            if (host)
            {
                var creator = Digest(browser);
                if (rooms.ContainsKey(name) || rooms.Count >= 256 || rooms.Values.Count(r => r.Creator == creator) >= 4)
                    throw new InvalidOperationException();
                room = new Room(name, clock.GetUtcNow() + Lifetime, creator);
                rooms.Add(name, room);
            }
            else
            {
                room = rooms.GetValueOrDefault(name) ?? throw new KeyNotFoundException();
                if (room.Closed || room.Eligible != 0 || room.Roster.Count >= 9 || room.Departed.Count >= 12 ||
                    room.Departed.Values.Contains(alias, StringComparer.OrdinalIgnoreCase) ||
                    room.Roster.Count(s => s.Active) >= MaxSeats ||
                    room.Roster.Any(s => s.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase)))
                    throw new KeyNotFoundException();
            }
            var seat = new Seat(room, alias, index, host);
            room.Roster.Add(seat);
            seats.Add(index, seat);
            room.Touch();
            return (key, Snapshot(seat));
        }
    }

    // Pending clients only wake on admission or revocation. Room activity is private.
    public async Task<TemporaryView> Updates(string key, string browser, int since, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Seat seat;
        Task signal;
        TimeSpan timeout;
        lock (gate)
        {
            seat = Require(key, browser);
            var room = seat.Room;
            if (since < 0) throw new ArgumentException();
            if (room.Closed || (seat.Active && room.Revision != since)) return Snapshot(seat);
            if (seat.Waiting) throw new InvalidOperationException();
            timeout = room.Until - clock.GetUtcNow();
            if (timeout <= TimeSpan.Zero) throw new UnauthorizedAccessException();
            signal = seat.Active ? room.Changed.Task : seat.Admitted.Task;
            seat.Waiting = true;
        }
        try
        {
            await signal.WaitAsync(timeout < WaitLimit ? timeout : WaitLimit, clock, ct);
        }
        catch (TimeoutException) { }
        finally { lock (gate) seat.Waiting = false; }
        ct.ThrowIfCancellationRequested();
        lock (gate) return Snapshot(Require(key, browser));
    }

    public TemporaryView? Step(string key, string browser, string operation, string text = "", Guid id = default)
    {
        lock (gate)
        {
            var seat = Require(key, browser);
            var room = seat.Room;
            if (operation == "read") return Snapshot(seat);
            if (operation == "leave" && !seat.Host)
            {
                if (seat.Active)
                {
                    room.Departed.Add(seat.Id, seat.Alias);
                    if (room.Eligible == 0 && !room.Closed) room.Options.Remove(seat.Id);
                }
                Revoke(seat);
                room.Touch();
                return null;
            }
            if (operation == "erase" && seat.Host && room.Closed)
            {
                Erase(room);
                return null;
            }
            if (!seat.Active || room.Closed) throw new InvalidOperationException();
            switch (operation)
            {
                case "admit" or "reject" when seat.Host && room.Eligible == 0:
                    var guest = room.Roster.SingleOrDefault(s => !s.Active && s.Id == id) ?? throw new InvalidOperationException();
                    if (operation == "reject") Revoke(guest);
                    else
                    {
                        if (room.Roster.Count(s => s.Active) >= MaxSeats) throw new InvalidOperationException();
                        guest.Active = true;
                        guest.Admitted.TrySetResult();
                        if (room.Roster.Count(s => s.Active) == MaxSeats) ClearRequests(room);
                    }
                    break;
                case "send":
                    Validate(text, 2000);
                    if (id == Guid.Empty) throw new ArgumentException();
                    var old = room.Lines.FirstOrDefault(line => line.Id == id);
                    if (old.Line != null)
                    {
                        if (old.Author != seat.Id || old.Line.Text != text) throw new InvalidOperationException();
                        return Snapshot(seat);
                    }
                    if (room.Lines.Count >= MaxMessages) throw new InvalidOperationException();
                    room.Lines.Add((id, seat.Id, new(room.Lines.Count + 1, seat.Alias, text)));
                    break;
                case "propose" when room.Eligible == 0:
                    Validate(text, 300);
                    if (room.Options.TryGetValue(seat.Id, out var existing))
                    {
                        if (existing != text) throw new InvalidOperationException();
                        return Snapshot(seat);
                    }
                    room.Options.Add(seat.Id, text);
                    break;
                case "open" when seat.Host && room.Eligible == 0 && room.Options.Count >= 2:
                    room.Eligible = room.Roster.Count(s => s.Active);
                    ClearRequests(room);
                    break;
                case "vote" when room.Eligible != 0 && room.Options.ContainsKey(id):
                    if (room.Ballots.TryGetValue(seat.Id, out var voted))
                    {
                        if (voted != id) throw new InvalidOperationException();
                        return Snapshot(seat);
                    }
                    room.Ballots.Add(seat.Id, id);
                    break;
                case "close" when seat.Host:
                    room.Closed = true;
                    ClearRequests(room);
                    break;
                default: throw new InvalidOperationException();
            }
            room.Touch();
            return Snapshot(seat);
        }
    }

    private void ClearRequests(Room room)
    {
        foreach (var seat in room.Roster.Where(s => !s.Active).ToArray()) Revoke(seat);
    }

    private static void Validate(string text, int max)
    {
        if (text.Length > max || string.IsNullOrWhiteSpace(text) ||
            text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))) throw new ArgumentException();
    }

    private static TemporaryView Snapshot(Seat seat)
    {
        var room = seat.Room;
        if (!seat.Active) return new(seat.Alias, room.Until, false, true, false, 0, [], [], [], [], false, false, 0, 0, null);
        var complete = room.Eligible > 0 && room.Ballots.Count == room.Eligible;
        var choices = room.Options.Select(o => new TemporaryChoice(o.Key,
            room.Departed.GetValueOrDefault(o.Key) ?? room.Roster.Single(s => s.Id == o.Key).Alias, o.Value,
            complete ? room.Ballots.Values.Count(v => v == o.Key) : null)).ToArray();
        string? result = null;
        if (complete)
        {
            int? best = choices.Max(c => c.Votes);
            var leaders = choices.Where(c => c.Votes == best).ToArray();
            result = leaders.Length == 1 ? "Decision by plurality: " + leaders[0].Text : "Tie. No decision.";
        }
        else if (room.Closed) result = "Closed without a completed vote. No decision.";
        return new(seat.Alias, room.Until, seat.Host, false, room.Closed, room.Revision,
            room.Roster.Where(s => s.Active).Select(s => s.Alias).ToArray(),
            seat.Host ? room.Roster.Where(s => !s.Active).Select(s => new TemporaryRequest(s.Id, s.Alias)).ToArray() : [],
            room.Lines.Select(l => l.Line).ToArray(), choices, room.Eligible > 0,
            room.Ballots.ContainsKey(seat.Id), room.Ballots.Count, room.Eligible, result);
    }
}
