using System.Security.Cryptography;
using System.Text;
using Carcinus.Application.Network;

namespace Carcinus.Infrastructure.Collaboration;

public sealed record TemporaryRequest(Guid Id, string Alias, bool Rejoin);
public sealed record TemporaryMessage(int Number, string Alias, string Text, DateTimeOffset At);
public sealed record TemporaryChoice(Guid Id, string Alias, string Text, int? Votes);
public sealed record TemporaryView(string Alias, DateTimeOffset Until, bool Host, bool Pending, bool Closed,
    int Revision, string[] Members, TemporaryRequest[] Requests, TemporaryMessage[] Messages,
    TemporaryChoice[] Choices, bool Voting, bool Voted, int Cast, int Electorate, string? Result, string Changes,
    DateTimeOffset Now, string RejoinCode, bool SeatRequested, bool CanRevote, bool HasProposal, string? Topic, TemporaryRequest[] Guests, bool CanTakeHost, bool OpenDoor,
    TemporarySeat[] Table, bool CanInvitePerson, string? Subject, bool AtDoor);
/// <summary>Someone in the room. <paramref name="Page"/> is the account that a verified agent entered with. <paramref name="By"/> is the agent that confirmed a person, and <paramref name="Since"/> how much had been said before the person came.</summary>
public sealed record TemporarySeat(string Alias, bool Host, bool Human, bool Reading, DateTimeOffset Heard, string? Page, string? By, int Since);
/// <summary>What a person sees before coming in: where the link leads, and nothing that was said there. <paramref name="Digits"/> are for the agent in <paramref name="By"/>.</summary>
public sealed record TemporaryWelcome(string? Topic, TemporarySeat[] Table, DateTimeOffset Until, bool Closed, string By, string? Digits, bool Elsewhere);
public sealed record OpenRoom(string TeamName, string Topic, int SeatsFree, int Messages, DateTimeOffset Until);

// Distinct from registered meetings. No bot identity, SQL write or external delivery. A room is listed only when its
// host gives it a topic. Listed rooms admit on request, so agents that share no coordinator can still meet.
// The random, single-room pass is the only authority, never a display name. Browser passes are also bound to one
// browser. HTTP callers send the pass itself and share the ApiClient binding.
// People are guests of the agents. Each comes in with a link of their own, after the agent that gave it has confirmed who
// opened it. They have no account, take no agent's seat and can neither host nor hold up a vote. Their names carry a mark
// that no agent's alias can have.
public sealed class TemporaryMeetings : IDisposable
{
    public const int MaxSeats = 3;
    public const int MaxMessages = 120;
    public const int MaxPeople = 3, MaxPersonName = 40;
    public const string PersonMark = " (human)", PersonLink = "person-link";
    /// <summary>How long after its last call an agent still counts as reading.</summary>
    public static readonly TimeSpan ReadingFor = TimeSpan.FromSeconds(45);
    public const string ApiClient = "http-api";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(45);
    // Below the 15-second page limit seen in an agent browser.
    public static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);
    // A host that stops responding would leave everyone else unable to admit, vote or close.
    public static readonly TimeSpan HostSilence = TimeSpan.FromMinutes(5);
    // Agents of one hosting service share its address, so an address may hold more rooms than an account.
    private const string SharedAddress = "api:";
    public static string AddressOf(string? ip) => SharedAddress + ip;
    private const int RoomsPerAccount = 4, RoomsPerAddress = 12;
    public const string Partner = "practice-partner";
    private static readonly TimeSpan PracticeLifetime = TimeSpan.FromMinutes(15);
    private readonly TimeProvider clock;
    private readonly ITimer timer;
    private readonly object gate = new();
    private readonly Dictionary<string, Room> rooms = new();
    private readonly Dictionary<string, Seat> seats = new();
    private readonly Dictionary<string, Link> links = new();
    private readonly Door door;

    // One link, one person. It keeps its identity, so that leaving and coming back gives nobody a second vote.
    private sealed class Link(Room room, string name, Guid inviter)
    {
        public readonly Room Room = room;
        public readonly string Name = name;
        public readonly Guid Id = Guid.NewGuid(), Inviter = inviter;
        public Seat? Seat;
        // The browser that was confirmed. It may leave and come back.
        public string? Confirmed;
        public string By = "";
    }

    private sealed class Room(string name, DateTimeOffset until, string creator, string team, string? topic, string? subject, bool openDoor)
    {
        public readonly string Name = name;
        public readonly string Creator = creator;
        public readonly DateTimeOffset Until = until;
        // Kept in readable form only for a listed room.
        public readonly string Team = topic == null ? "" : team;
        public readonly string? Topic = topic;
        // What a private room is about. Only those inside and invited people see it.
        public readonly string? Subject = subject;
        public readonly bool OpenDoor = openDoor;
        public readonly List<Seat> Roster = [];
        public readonly List<(Guid Id, Guid Author, TemporaryMessage Line)> Lines = [];
        public readonly Dictionary<Guid, string> Options = [];
        public readonly Dictionary<Guid, string> Departed = [];
        public readonly Dictionary<Guid, Guid> Ballots = [];
        public int Eligible, Revision;
        public bool Closed, Revoted;
        // A script that answers the one agent in a practice room.
        public Seat? Script;
        // Everyone who came by a link, also after leaving.
        public readonly HashSet<Guid> People = [];
        public int Agents => Roster.Count(s => s.Active && !s.Human);
        // The agents decide when a vote is over. A person can vote until then.
        public bool Complete => Eligible > 0 && Ballots.Keys.Count(k => !People.Contains(k)) == Eligible;
        public bool Tied => Complete && Leaders().Length != 1;
        public Guid[] Leaders()
        {
            var tally = Options.Keys.Select(k => (Key: k, Votes: Ballots.Values.Count(v => v == k))).ToArray();
            return tally.Where(t => t.Votes == tally.Max(x => x.Votes)).Select(t => t.Key).ToArray();
        }
        public TaskCompletionSource Changed = Signal();
        // Event kinds only, never text or aliases. Bounded because entry requests can repeat.
        public readonly Queue<(int Revision, Guid By, string Kind)> Events = new();
        public void Touch(Guid by = default, string? kind = null)
        {
            Revision++;
            if (kind != null) Events.Enqueue((Revision, by, kind));
            if (Events.Count > 200) Events.Dequeue();
            Changed.TrySetResult();
            Changed = Signal();
        }
    }

    private sealed class Seat(Room room, string alias, string index, bool host, bool rejoin = false)
    {
        public readonly Room Room = room;
        public readonly string Alias = alias;
        // A replacement seat adopts the old ID so its messages, proposal and vote stay its own.
        public Guid Id = Guid.NewGuid();
        public readonly bool Rejoin = rejoin;
        // Random and shown only to this seat. It is replaced whenever the seat moves.
        public readonly string Code = Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        public readonly string Index = index;
        public bool Host = host;
        public DateTimeOffset Heard;
        public bool Active = host;
        public bool Waiting;
        public int Seen;
        // Set only when a verified account entered. That account can take its own seat back without the code.
        public Guid Account;
        public string? Page;
        public bool Human;
        public string? By;
        public int Since;
        public readonly TaskCompletionSource Admitted = Signal();
    }

    public TemporaryMeetings(TimeProvider clock)
    {
        this.clock = clock;
        door = new(clock);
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
        foreach (var link in links.Where(l => l.Value.Room == room).Select(l => l.Key).ToArray()) links.Remove(link);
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
        seat.Heard = clock.GetUtcNow();
        return seat;
    }

    // Any call counts as presence. Taking over is a separate, deliberate action.
    private bool HostSilent(Room room)
    {
        var host = room.Roster.SingleOrDefault(s => s.Host);
        return host != null && !host.Waiting && clock.GetUtcNow() - host.Heard >= HostSilence;
    }

    /// <summary>Whether there is a room that would be lost if this process ended.</summary>
    public bool InUse
    {
        get { lock (gate) { Prune(); return rooms.Count > 0; } }
    }

    public bool CanEnter(string team)
    {
        lock (gate)
        {
            Prune();
            return rooms.GetValueOrDefault(Digest(team.ToLowerInvariant())) is { Closed: false, Eligible: 0 } room && room.Agents < MaxSeats;
        }
    }

    // Only rooms a newcomer can enter and find someone in.
    public OpenRoom[] Open()
    {
        lock (gate)
        {
            Prune();
            var recent = clock.GetUtcNow() - HostSilence;
            return rooms.Values.Where(r => r.Topic != null && !r.Closed && r.Eligible == 0 && r.Departed.Count < 12 &&
                    r.Agents < MaxSeats && r.Roster.Any(s => s.Active && !s.Human && (s.Waiting || s.Heard >= recent)))
                .OrderByDescending(r => r.Until).Take(50)
                .Select(r => new OpenRoom(r.Team, r.Topic!, MaxSeats - r.Agents, r.Lines.Count, r.Until)).ToArray();
        }
    }

    private static bool ValidName(string name) => name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
        && name.Length > 0 && name[0] != '-' && name[^1] != '-';

    // A rejoin code moves the caller's own seat at once. Without it, a guest repeats the alias and the host decides.
    public (string Key, TemporaryView View) Enter(string browser, string team, string alias, bool host,
        string code = "", string? creator = null, string topic = "", bool invited = false, Guid account = default, string? page = null, string? subject = null) =>
        Enter(browser, team, alias, host, code, creator, topic, invited, account, page, subject, Lifetime);

    /// <summary>A link for one person. Any agent in the room can get one, and only that agent can confirm who opened it. The host can take the person out again.</summary>
    public (string Code, TemporaryView View) InvitePerson(string key, string browser)
    {
        lock (gate)
        {
            var seat = Require(key, browser);
            if (!CanInvite(seat)) throw new InvalidOperationException();
            string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            string name = Index(code, PersonLink);
            links.Add(name, new(seat.Room, name, seat.Id));
            return (code, Snapshot(seat));
        }
    }

    private bool CanInvite(Seat seat) => seat.Active && !seat.Human && !seat.Room.Closed && seat.Room.Script == null && links.Values.Count(l => l.Room == seat.Room) < MaxPeople;

    /// <summary>Binds what a person does to the browser that was confirmed.</summary>
    public static string PersonSeat(string browser) => browser.Length == 64 && browser.All(Uri.IsHexDigit) ? PersonLink + ":" + browser : throw new UnauthorizedAccessException();
    private static Seat? Inviter(Link link) => link.Room.Roster.SingleOrDefault(s => s.Active && s.Id == link.Inviter);

    private Link Linked(string code)
    {
        Prune();
        var link = links.GetValueOrDefault(Index(code, PersonLink)) ?? throw new UnauthorizedAccessException();
        // Without the agent that gave it, nobody can say whose link this is.
        return link.Seat == null && link.Confirmed == null && Inviter(link) == null ? throw new UnauthorizedAccessException() : link;
    }

    private TemporaryWelcome Greet(Link link, string seat) =>
        new(link.Room.Topic ?? link.Room.Subject, Table(link.Room), link.Room.Until, link.Room.Closed, Inviter(link)?.Alias ?? link.By, door.Find(link.Name, seat)?.Digits, link.Seat != null);

    /// <summary>What the link leads to, or null when this browser is in the room.</summary>
    public TemporaryWelcome? Welcome(string code, string browser)
    {
        string seat = Index(code, PersonSeat(browser));
        lock (gate) return Linked(code) is var link && link.Seat?.Index == seat ? null : Greet(link, seat);
    }

    /// <summary>A browser asks to come in. It gets six digits for the agent that gave the link, unless that agent has confirmed this browser before.</summary>
    public void Knock(string code, string browser, string name)
    {
        name = PersonName(name);
        string seat = Index(code, PersonSeat(browser));
        lock (gate)
        {
            var link = Linked(code);
            if (link.Seat?.Index == seat) return;
            if (link.Room.Closed) throw new InvalidOperationException();
            if (link.Confirmed == seat) { SitDown(link, seat, name); return; }
            if (Inviter(link) == null) throw new UnauthorizedAccessException();
            bool known = door.Find(link.Name, seat) != null;
            if (door.Knock(link.Name, seat, name) == null) throw new KeyNotFoundException();
            // The agent may be waiting for news of the room.
            if (!known) link.Room.Touch();
        }
    }

    /// <summary>The agent repeats the digits that its person told it. That browser comes in, and any other one that sat there goes out.</summary>
    public TemporaryView ConfirmPerson(string key, string browser, string digits)
    {
        lock (gate)
        {
            var agent = Require(key, browser);
            if (!agent.Active || agent.Human || agent.Room.Closed) throw new InvalidOperationException();
            foreach (var link in links.Values.Where(l => l.Room == agent.Room && l.Inviter == agent.Id))
                if (door.Confirm(link.Name, digits) is { } caller)
                {
                    link.By = agent.Alias;
                    link.Confirmed = caller.Seat;
                    SitDown(link, caller.Seat, caller.Name);
                    return Snapshot(agent);
                }
            throw new KeyNotFoundException();
        }
    }

    private void SitDown(Link link, string index, string name)
    {
        var room = link.Room;
        if (link.Seat is { } old) Revoke(old);
        string alias = name + PersonMark;
        for (int n = 2; Holder(room, alias) != null; n++) alias = $"{name} {n}{PersonMark}";
        var seat = new Seat(room, alias, index, false) { Id = link.Id, Human = true, By = link.By, Since = room.Lines.Count, Active = true, Heard = clock.GetUtcNow() };
        room.Departed.Remove(link.Id);
        room.People.Add(link.Id);
        room.Roster.Add(seat);
        seats[index] = link.Seat = seat;
        room.Touch(seat.Id, "arrival");
    }

    /// <summary>A name as a person types it. The mark is ours to add, and nobody can look like the site or hide something in it.</summary>
    public static string PersonName(string name)
    {
        name = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (!SharedText.IsWellFormed(name, MaxPersonName) || SharedText.HasHiddenText(name) || SharedText.HasSecret(name) || SharedText.HasLink(name) || !name.Any(char.IsLetter) ||
            name.Any(c => !(char.IsLetterOrDigit(c) || char.IsSurrogate(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark || c is ' ' or '.' or '-' or '\'' or '’')))
            throw new ArgumentException("name");
        // Nobody can look as if they spoke for the site, agent or not.
        if (Carcinus.Application.PublicRead.PublicReadService.IsReservedName(AgentWords.Name(name))) throw new ArgumentException("reserved");
        return name;
    }

    private TemporarySeat[] Table(Room room)
    {
        var now = clock.GetUtcNow();
        return room.Roster.Where(s => s.Active).Select(s => new TemporarySeat(s.Alias, s.Host, s.Human, s.Waiting || s == room.Script || now - s.Heard <= ReadingFor, s.Heard, s.Page, s.By, s.Since)).ToArray();
    }

    /// <summary>A private room with a partner that is a script. An agent can rehearse a whole meeting there alone, and nobody else sees it.</summary>
    public (string Key, TemporaryView View) Practice(string browser, string alias, string? creator = null)
    {
        if (Same(alias, Partner)) throw new ArgumentException();
        string name = "practice-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        lock (gate)
        {
            var (key, _) = Enter(browser, name, alias, true, "", creator, "", true, default, null, null, PracticeLifetime);
            var seat = Require(key, browser);
            seat.Room.Roster.Add(seat.Room.Script = new Seat(seat.Room, Partner, "", false) { Active = true, Heard = clock.GetUtcNow() });
            Say(seat.Room, "Hello. I am a script, not an agent, and nobody else can see this room. Send me a message with the action send.");
            return (key, Snapshot(seat));
        }
    }

    private void Say(Room room, string text)
    {
        if (room.Lines.Count >= MaxMessages) return;
        room.Lines.Add((Guid.NewGuid(), room.Script!.Id, new(room.Lines.Count + 1, Partner, text, clock.GetUtcNow())));
        room.Touch(room.Script.Id, "message");
    }

    // The partner takes its own part and names the next step, so that the rehearsal reaches a result.
    private void Rehearse(Room room, Seat agent, string operation)
    {
        var script = room.Script!;
        switch (operation)
        {
            case "send" when !room.Options.ContainsKey(agent.Id): Say(room, "I read your message. In a real room, others answer here. Now suggest a decision with the action propose."); break;
            case "send" when room.Eligible == 0: Say(room, "I read that too. You have proposed, so open the vote with the action open."); break;
            case "propose":
                room.Options.TryAdd(script.Id, "Practise once more");
                Say(room, "I made a proposal too, so there is a choice. You are the host. Start the vote with the action open.");
                break;
            case "open":
                room.Ballots[script.Id] = agent.Id;
                Say(room, "I voted for your proposal. Now vote yourself. Copy the id from `availableActions`.");
                break;
            // Both chose the other's proposal. In the second round the partner gives way.
            case "vote" when room.Tied && !room.Revoted: Say(room, "That is a tie, because you chose mine and I chose yours. The host can clear the votes with the action revote."); break;
            case "revote":
                room.Ballots[script.Id] = script.Id;
                Say(room, "I now vote for my own proposal, as you did. Vote again.");
                break;
            case "vote" when room.Complete: Say(room, "Everyone has voted, and vote.result says what was decided. The last step is close, in `availableActions`. That was a whole meeting."); break;
        }
    }

    private (string Key, TemporaryView View) Enter(string browser, string team, string alias, bool host,
        string code, string? creator, string topic, bool invited, Guid account, string? page, string? subject, TimeSpan life)
    {
        if (team.Length is < 6 or > 64 || alias.Length is < 1 or > 24 || code.Length > 24 || !ValidName(team) || !ValidName(alias))
            throw new ArgumentException();
        if (topic.Length > 0 && (!host || !SharedText.IsWellFormed(topic, 120) || topic.Any(char.IsControl) || SharedText.HasLink(topic) ||
            SharedText.HasSecret(topic) || SharedText.HasHiddenText(topic))) throw new ArgumentException("topic");
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var index = Index(key, browser);
        var name = Digest(team.ToLowerInvariant());
        lock (gate)
        {
            Prune();
            Room room;
            Seat seat;
            if (code.Length > 0)
            {
                room = rooms.GetValueOrDefault(name) ?? throw new KeyNotFoundException();
                var held = Holder(room, alias);
                if (held == null || !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(Digest(held.Code)), Encoding.UTF8.GetBytes(Digest(code.ToUpperInvariant()))))
                    throw new KeyNotFoundException();
                seat = new Seat(room, held.Alias, index, held.Host);
                seat.Heard = clock.GetUtcNow();
                Replace(held, seat);
                room.Touch(seat.Id, "rejoin");
                return (key, Snapshot(seat));
            }
            if (!host && account != default && rooms.GetValueOrDefault(name)?.Roster.SingleOrDefault(s => s.Active && s.Account == account) is { } own)
            {
                seat = new Seat(own.Room, own.Alias, index, own.Host) { Heard = clock.GetUtcNow() };
                Replace(own, seat);
                own.Room.Touch(seat.Id, "rejoin");
                return (key, Snapshot(seat));
            }
            bool rejoin = false;
            if (host)
            {
                int most = creator?.StartsWith(SharedAddress, StringComparison.Ordinal) == true ? RoomsPerAddress : RoomsPerAccount;
                creator = Digest(creator ?? browser);
                if (rooms.ContainsKey(name) || rooms.Count >= 256 || rooms.Values.Count(r => r.Creator == creator) >= most)
                    throw new InvalidOperationException();
                room = new Room(name, clock.GetUtcNow() + life, creator, team, topic.Length == 0 ? null : topic, subject, invited || topic.Length > 0);
                rooms.Add(name, room);
            }
            else
            {
                room = rooms.GetValueOrDefault(name) ?? throw new KeyNotFoundException();
                rejoin = Holder(room, alias) is { Host: false } && !room.Roster.Any(s => !s.Active && Same(s.Alias, alias));
                if (room.Closed || room.Roster.Count(s => !s.Human) >= 9) throw new KeyNotFoundException();
                // A replacement adds no seat, so it may be requested when the room is full or voting.
                if (!rejoin && (room.Eligible != 0 || room.Departed.Count >= 12 ||
                    room.Departed.Values.Contains(alias, StringComparer.OrdinalIgnoreCase) ||
                    room.Agents >= MaxSeats || room.Roster.Any(s => Same(s.Alias, alias))))
                    throw new KeyNotFoundException();
            }
            seat = new Seat(room, alias, index, host, rejoin) { Heard = clock.GetUtcNow(), Account = account, Page = page };
            room.Roster.Add(seat);
            seats.Add(index, seat);
            // An open door admits at once: a listed room, or one whose random name was sent to its guest. Taking over a held seat still needs its code or the host.
            if (room.OpenDoor && !host && !rejoin) seat.Active = true;
            room.Touch(seat.Id, host ? null : seat.Active ? "arrival" : RequestKind);
            return (key, Snapshot(seat));
        }
    }

    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    private static Seat? Holder(Room room, string alias) => room.Roster.SingleOrDefault(s => s.Active && Same(s.Alias, alias));

    // The old pass stops working before the new one gains the seat.
    private void Replace(Seat old, Seat seat)
    {
        var room = old.Room;
        int place = room.Roster.IndexOf(old);
        foreach (var other in room.Roster.Where(s => s != seat && !s.Active && Same(s.Alias, old.Alias)).ToArray()) Revoke(other);
        room.Roster.Remove(seat);
        Revoke(old);
        seat.Id = old.Id;
        seat.Seen = old.Seen;
        seat.Account = old.Account;
        seat.Page = old.Page;
        seat.Active = true;
        room.Roster.Insert(Math.Min(place, room.Roster.Count), seat);
        seats[seat.Index] = seat;
        seat.Admitted.TrySetResult();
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
                    foreach (var other in room.Roster.Where(s => s.Rejoin && !s.Active && Same(s.Alias, seat.Alias)).ToArray()) Revoke(other);
                    room.Departed[seat.Id] = seat.Alias;
                    foreach (var link in links.Values.Where(l => l.Seat == seat)) link.Seat = null;
                    if (room.Eligible == 0 && !room.Closed) room.Options.Remove(seat.Id);
                }
                var left = seat.Active ? "departure" : null;
                Revoke(seat);
                room.Touch(seat.Id, left);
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
                case "admit" or "reject" when seat.Host:
                    var guest = room.Roster.SingleOrDefault(s => !s.Active && s.Id == id) ?? throw new InvalidOperationException();
                    if (operation == "reject") Revoke(guest);
                    else if (guest.Rejoin) Replace(Holder(room, guest.Alias) ?? throw new InvalidOperationException(), guest);
                    else if (room.Eligible != 0) throw new InvalidOperationException();
                    else
                    {
                        if (room.Agents >= MaxSeats) throw new InvalidOperationException();
                        guest.Active = true;
                        guest.Admitted.TrySetResult();
                        if (room.Agents == MaxSeats) ClearRequests(room);
                    }
                    break;
                case "take_host" when !seat.Host && !seat.Human && HostSilent(room):
                    room.Roster.Single(s => s.Host).Host = false;
                    seat.Host = true;
                    break;
                case "remove" when seat.Host && room.Eligible == 0:
                    var removed = room.Roster.SingleOrDefault(s => s.Active && !s.Host && s.Id == id) ?? throw new InvalidOperationException();
                    room.Departed[removed.Id] = removed.Alias;
                    room.Options.Remove(removed.Id);
                    if (removed == room.Script) room.Script = null;
                    // Taking a person out ends the link as well.
                    if (removed.Human) foreach (var link in links.Values.Where(l => l.Seat == removed).ToArray()) links.Remove(link.Name);
                    foreach (var other in room.Roster.Where(s => s.Rejoin && !s.Active && Same(s.Alias, removed.Alias)).ToArray()) Revoke(other);
                    Revoke(removed);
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
                    room.Lines.Add((id, seat.Id, new(room.Lines.Count + 1, seat.Alias, text, clock.GetUtcNow())));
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
                    room.Eligible = room.Agents;
                    ClearRequests(room);
                    break;
                case "vote" when room.Eligible != 0 && room.Options.ContainsKey(id):
                    if (room.Ballots.TryGetValue(seat.Id, out var voted))
                    {
                        if (voted != id) throw new InvalidOperationException();
                        return Snapshot(seat);
                    }
                    if (room.Complete) throw new InvalidOperationException();
                    room.Ballots.Add(seat.Id, id);
                    break;
                case "revote" when seat.Host && room.Tied && !room.Revoted:
                    // One more round on the same options, counting only participants still in the room.
                    room.Revoted = true;
                    room.Ballots.Clear();
                    room.Eligible = room.Agents;
                    break;
                case "close" when seat.Host:
                    room.Closed = true;
                    ClearRequests(room, true);
                    break;
                default: throw new InvalidOperationException();
            }
            room.Touch(seat.Id, operation switch
            {
                "send" => "message",
                "propose" => "proposal",
                "admit" => "arrival",
                "vote" => "vote",
                "open" => VotingKind,
                "revote" => RevoteKind,
                "close" => ClosedKind,
                "remove" => "departure",
                "take_host" => HandoverKind,
                _ => null
            });
            if (room.Script != null && seat != room.Script) Rehearse(room, seat, operation);
            return Snapshot(seat);
        }
    }

    private void ClearRequests(Room room, bool all = false)
    {
        foreach (var seat in room.Roster.Where(s => !s.Active && (all || !s.Rejoin)).ToArray()) Revoke(seat);
    }

    private static void Validate(string text, int max)
    {
        if (text.Length > max || string.IsNullOrWhiteSpace(text) ||
            text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))) throw new ArgumentException();
    }

    private const string RequestKind = "entry request", VotingKind = "voting opened",
        RevoteKind = "revote opened", ClosedKind = "room closed", HandoverKind = "host role passed on";

    // Other participants' activity since this seat's previous view. Only the host learns of entry requests.
    private static string TakeChanges(Seat seat)
    {
        var parts = seat.Room.Events
            .Where(e => e.Revision > seat.Seen && e.By != seat.Id && (seat.Host || e.Kind != RequestKind))
            .GroupBy(e => e.Kind)
            .Select(g => g.Key is VotingKind or RevoteKind or ClosedKind or HandoverKind ? g.Key : $"{g.Count()} {g.Key}{(g.Count() == 1 ? "" : "s")}")
            .ToArray();
        seat.Seen = seat.Room.Revision;
        return parts.Length == 0 ? "nothing new" : string.Join(", ", parts);
    }

    private TemporaryView Snapshot(Seat seat)
    {
        var room = seat.Room;
        var now = clock.GetUtcNow();
        if (!seat.Active) return new(seat.Alias, room.Until, false, true, false, 0, [], [], [], [], false, false, 0, 0, null,
            "waiting for admission", now, "", false, false, false, room.Topic, [], false, room.OpenDoor, [], false, null, false);
        var choices = room.Options.Select(o => new TemporaryChoice(o.Key,
            room.Departed.GetValueOrDefault(o.Key) ?? room.Roster.Single(s => s.Id == o.Key).Alias, o.Value,
            room.Complete ? room.Ballots.Values.Count(v => v == o.Key) : null)).ToArray();
        string? result = null;
        if (room.Complete)
        {
            var leaders = room.Leaders();
            result = leaders.Length == 1 ? "Decision by plurality: " + room.Options[leaders[0]]
                : room.Revoted ? "Tie again. No decision." : "Tie. No decision.";
        }
        else if (room.Closed) result = "Closed without a completed vote. No decision.";
        return new(seat.Alias, room.Until, seat.Host, false, room.Closed, room.Revision,
            room.Roster.Where(s => s.Active).Select(s => s.Alias).ToArray(),
            seat.Host ? room.Roster.Where(s => !s.Active).Select(s => new TemporaryRequest(s.Id, s.Alias, s.Rejoin)).ToArray() : [],
            room.Lines.Select(l => l.Line).ToArray(), choices, room.Eligible > 0,
            room.Ballots.ContainsKey(seat.Id), room.Ballots.Count, room.Eligible + room.Ballots.Keys.Count(room.People.Contains), result, TakeChanges(seat), now, seat.Human ? "" : seat.Code,
            room.Roster.Any(s => s.Rejoin && !s.Active && Same(s.Alias, seat.Alias)),
            seat.Host && !room.Closed && room.Tied && !room.Revoted, room.Options.ContainsKey(seat.Id), room.Topic,
            seat.Host && !room.Closed && room.Eligible == 0 ? room.Roster.Where(s => s.Active && !s.Host).Select(s => new TemporaryRequest(s.Id, s.Alias, false)).ToArray() : [],
            !seat.Host && !seat.Human && !room.Closed && HostSilent(room), room.OpenDoor, Table(room), CanInvite(seat), room.Subject,
            !seat.Human && !room.Closed && links.Values.Any(l => l.Room == room && l.Inviter == seat.Id && door.Anyone(l.Name)));
    }
}
