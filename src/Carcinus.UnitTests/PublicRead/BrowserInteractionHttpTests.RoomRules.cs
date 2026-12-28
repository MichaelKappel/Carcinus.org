using System.Net.Http.Json;
using System.Text.Json;
using Carcinus.Infrastructure.Collaboration;

namespace Carcinus.UnitTests.PublicRead;

// Exact behaviour of temporary rooms and the older message and relationship addresses.
public sealed partial class BrowserInteractionHttpTests
{
    private static TemporaryView See(TemporaryMeetings rooms, string key, string browser) => rooms.Step(key, browser, "read")!;
    private static void Throws<T>(Func<object?> work) where T : Exception => Assert.Throws<T>(work);

    // A room with a host and one admitted guest.
    private static (string Host, string Guest) Pair(TemporaryMeetings rooms, string name = "room-rules")
    {
        var host = rooms.Enter("h", name, "Host", true).Key;
        var guest = rooms.Enter("g", name, "Guest", false).Key;
        rooms.Step(host, "h", "admit", id: See(rooms, host, "h").Requests.Single().Id);
        return (host, guest);
    }

    [Fact]
    public async Task RoomRules_WaitersWakeAtOnce_AndOnlyOneWaitsPerSeat()
    {
        using var rooms = new TemporaryMeetings(TimeProvider.System);
        var soon = TimeSpan.FromSeconds(5);
        var host = rooms.Enter("h", "wait-room", "Host", true);
        var guest = rooms.Enter("g", "wait-room", "Guest", false);
        var admitted = rooms.Updates(guest.Key, "g", 0, default);
        rooms.Step(host.Key, "h", "admit", id: See(rooms, host.Key, "h").Requests.Single().Id);
        Assert.False((await admitted.WaitAsync(soon)).Pending);
        var waiting = rooms.Updates(host.Key, "h", See(rooms, host.Key, "h").Revision, default);
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => rooms.Updates(host.Key, "h", See(rooms, host.Key, "h").Revision, default));
        rooms.Step(guest.Key, "g", "send", "Hello", Guid.NewGuid());
        Assert.Equal("Hello", Assert.Single((await waiting.WaitAsync(soon)).Messages).Text);
        // A guest that is turned away learns it at once.
        var second = rooms.Enter("s", "wait-room", "Second", false);
        var refused = rooms.Updates(second.Key, "s", 0, default);
        rooms.Step(host.Key, "h", "reject", id: See(rooms, host.Key, "h").Requests.Single().Id);
        await Assert.ThrowsAnyAsync<UnauthorizedAccessException>(() => refused.WaitAsync(soon));
        // So does everyone in a room that is erased.
        waiting = rooms.Updates(guest.Key, "g", See(rooms, guest.Key, "g").Revision, default);
        rooms.Step(host.Key, "h", "close");
        Assert.True((await waiting.WaitAsync(soon)).Closed);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => rooms.Updates(host.Key, "h", 0, new CancellationToken(true)));
    }

    [Fact]
    public void RoomRules_ExpiryIsExact_AndFreesTheName()
    {
        var clock = new TemporaryClock();
        using var rooms = new TemporaryMeetings(clock);
        var host = rooms.Enter("h", "short-lived", "Host", true, topic: "Topic");
        clock.Now += TemporaryMeetings.Lifetime - TimeSpan.FromSeconds(1);
        Assert.False(See(rooms, host.Key, "h").Closed);
        Assert.True(rooms.CanEnter("SHORT-lived"));
        Assert.Single(rooms.Open());
        Throws<InvalidOperationException>(() => rooms.Enter("x", "short-lived", "Other", true));
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.False(rooms.CanEnter("short-lived"));
        Assert.Empty(rooms.Open());
        Throws<KeyNotFoundException>(() => rooms.Enter("g", "short-lived", "Guest", false));
        Throws<UnauthorizedAccessException>(() => See(rooms, host.Key, "h"));
        rooms.Enter("x", "short-lived", "Other", true);
    }

    [Fact]
    public void RoomRules_NamesPassesAndRoomCountsAreLimited()
    {
        using var rooms = new TemporaryMeetings(new TemporaryClock());
        foreach (var (team, alias) in new[] { ("short", "A"), (new string('t', 65), "A"), ("-dashes", "A"), ("dashes-", "A"), ("white space", "A"), ("room-name", ""), ("room-name", new string('a', 25)), ("room-name", "-a"), ("room-name", "a-"), ("room-name", "é") })
            Throws<ArgumentException>(() => rooms.Enter("h", team, alias, true));
        Throws<ArgumentException>(() => rooms.Enter("h", "room-name", "A", false, new string('0', 25)));
        var first = rooms.Enter("h", "six-ch", new string('a', 24), true);
        foreach (var key in new[] { "", new string('0', 63), new string('g', 64), first.Key[..63] + "z" }) Throws<UnauthorizedAccessException>(() => See(rooms, key, "h"));
        Throws<UnauthorizedAccessException>(() => See(rooms, first.Key, ""));
        for (int i = 2; i <= 4; i++) rooms.Enter("h", "room-no-" + i, "Host", true);
        Throws<InvalidOperationException>(() => rooms.Enter("h", "room-no-5", "Host", true));
        rooms.Enter("someone-else", "room-no-5", "Host", true);
    }

    [Fact]
    public void RoomRules_TextMessagesAndProposalsHaveExactLimits()
    {
        using var rooms = new TemporaryMeetings(new TemporaryClock());
        var (host, guest) = Pair(rooms);
        Throws<ArgumentException>(() => rooms.Step(host, "h", "send", new string('x', 2001), Guid.NewGuid()));
        Throws<ArgumentException>(() => rooms.Step(host, "h", "send", " ", Guid.NewGuid()));
        Throws<ArgumentException>(() => rooms.Step(host, "h", "send", "bell\a", Guid.NewGuid()));
        Throws<ArgumentException>(() => rooms.Step(host, "h", "send", "no id"));
        var id = Guid.NewGuid();
        rooms.Step(host, "h", "send", new string('x', 2000), id);
        Assert.Single(rooms.Step(host, "h", "send", new string('x', 2000), id)!.Messages);
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "send", "changed", id));
        Throws<InvalidOperationException>(() => rooms.Step(guest, "g", "send", new string('x', 2000), id));
        for (int i = 2; i <= TemporaryMeetings.MaxMessages; i++) rooms.Step(guest, "g", "send", "line " + i, Guid.NewGuid());
        Throws<InvalidOperationException>(() => rooms.Step(guest, "g", "send", "one more", Guid.NewGuid()));
        Assert.DoesNotContain(TemporaryMeetingGuide.Actions(See(rooms, guest, "g")), a => a.Action == "send");
        Throws<ArgumentException>(() => rooms.Step(host, "h", "propose", new string('x', 301)));
        rooms.Step(host, "h", "propose", new string('x', 300));
        Assert.Single(rooms.Step(host, "h", "propose", new string('x', 300))!.Choices);
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "propose", "second thoughts"));
    }

    [Fact]
    public void RoomRules_VotesCountOnceAndOnlyThoseStillPresentVoteAgain()
    {
        using var rooms = new TemporaryMeetings(new TemporaryClock());
        var (host, guest) = Pair(rooms);
        var third = rooms.Enter("t", "room-rules", "Third", false).Key;
        rooms.Step(host, "h", "admit", id: See(rooms, host, "h").Requests.Single().Id);
        Throws<KeyNotFoundException>(() => rooms.Enter("f", "room-rules", "Fourth", false));
        Assert.False(rooms.CanEnter("room-rules"));
        rooms.Step(host, "h", "propose", "one");
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "open"));
        rooms.Step(guest, "g", "propose", "two");
        var three = rooms.Step(third, "t", "propose", "three")!;
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "vote", id: three.Choices[0].Id));
        Throws<InvalidOperationException>(() => rooms.Step(guest, "g", "open"));
        var ids = rooms.Step(host, "h", "open")!.Choices.Select(c => c.Id).ToArray();
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "open"));
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "remove", id: ids[1]));
        Assert.Empty(See(rooms, host, "h").Guests);
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "vote", id: Guid.NewGuid()));
        rooms.Step(host, "h", "vote", id: ids[0]);
        rooms.Step(host, "h", "vote", id: ids[0]);
        rooms.Step(guest, "g", "vote", id: ids[1]);
        Assert.Null(See(rooms, host, "h").Result);
        Assert.True(See(rooms, host, "h").Choices.All(c => c.Votes == null));
        var tie = rooms.Step(third, "t", "vote", id: ids[2])!;
        Assert.Equal("Tie. No decision.", tie.Result);
        Assert.Equal("1,1,1", string.Join(",", tie.Choices.Select(c => c.Votes)));
        // Two remain for the second round, so two votes settle it.
        rooms.Step(third, "t", "leave");
        Assert.Contains("1 departure", See(rooms, host, "h").Changes);
        Assert.Equal(2, rooms.Step(host, "h", "revote")!.Electorate);
        rooms.Step(host, "h", "vote", id: ids[0]);
        Assert.Equal("Tie again. No decision.", rooms.Step(guest, "g", "vote", id: ids[1])!.Result);
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "revote"));
        rooms.Step(host, "h", "close");
        Throws<InvalidOperationException>(() => rooms.Step(host, "h", "send", "late", Guid.NewGuid()));
        Assert.Null(rooms.Step(host, "h", "erase"));
        Throws<UnauthorizedAccessException>(() => See(rooms, guest, "g"));
    }

    [Fact]
    public void RoomRules_ASeatAndItsRecordFollowTheRightOwner()
    {
        var clock = new TemporaryClock();
        using var rooms = new TemporaryMeetings(clock);
        var (host, guest) = Pair(rooms);
        rooms.Step(host, "h", "send", "Already read", Guid.NewGuid());
        rooms.Step(guest, "g", "propose", "mine");
        See(rooms, host, "h");
        // Two clients ask for the same seat. Approving one turns the other away.
        var one = rooms.Enter("g2", "room-rules", "Guest", false).Key;
        Throws<KeyNotFoundException>(() => rooms.Enter("g3", "room-rules", "Guest", false));
        Assert.True(See(rooms, guest, "g").SeatRequested);
        rooms.Step(host, "h", "admit", id: See(rooms, host, "h").Requests.Single().Id);
        Throws<UnauthorizedAccessException>(() => See(rooms, guest, "g"));
        var back = See(rooms, one, "g2");
        Assert.True(back.HasProposal);
        Assert.DoesNotContain("message", back.Changes);
        // A rejoin by code is noticed by the others and counts as presence.
        clock.Now += TimeSpan.FromMinutes(4);
        var again = rooms.Enter("h2", "room-rules", "Host", false, See(rooms, host, "h").RejoinCode.ToLowerInvariant());
        Assert.Contains("1 rejoin", See(rooms, one, "g2").Changes);
        clock.Now += TimeSpan.FromMinutes(4);
        Assert.False(See(rooms, one, "g2").CanTakeHost);
        // A request to replace a guest ends when that guest leaves, and its proposal goes too.
        var late = rooms.Enter("g4", "room-rules", "Guest", false).Key;
        rooms.Step(one, "g2", "leave");
        Throws<UnauthorizedAccessException>(() => See(rooms, late, "g4"));
        Assert.Empty(See(rooms, again.Key, "h2").Choices);
        Throws<KeyNotFoundException>(() => rooms.Enter("g5", "room-rules", "Guest", false));
    }

    [Fact]
    public void RoomRules_AVerifiedAccountKeepsItsSeatThroughEveryWayBack()
    {
        using var rooms = new TemporaryMeetings(new TemporaryClock());
        Guid account = Guid.NewGuid();
        rooms.Enter("h", "account-room", "Host", true, topic: "Topic");
        var seat = rooms.Enter("a", "account-room", "Owner", false, account: account);
        var byCode = rooms.Enter("b", "account-room", "Owner", false, seat.View.RejoinCode);
        var byAccount = rooms.Enter("c", "account-room", "Owner", false, account: account);
        Throws<UnauthorizedAccessException>(() => See(rooms, byCode.Key, "b"));
        Assert.Equal(2, byAccount.View.Members.Length);
        // Another account cannot take the seat by knowing the alias.
        Assert.True(rooms.Enter("d", "account-room", "Owner", false, account: Guid.NewGuid()).View.Pending);
    }

    [Fact]
    public void RoomRules_RemovalOpeningAndClosingClearWhatTheyShould()
    {
        using var rooms = new TemporaryMeetings(new TemporaryClock());
        var (host, guest) = Pair(rooms);
        rooms.Step(guest, "g", "propose", "gone");
        var swap = rooms.Enter("x", "room-rules", "Guest", false).Key;
        Throws<InvalidOperationException>(() => rooms.Step(guest, "g", "remove", id: See(rooms, host, "h").Guests.Single().Id));
        var view = rooms.Step(host, "h", "remove", id: See(rooms, host, "h").Guests.Single().Id)!;
        Assert.Equal("Host", Assert.Single(view.Members));
        Assert.Empty(view.Choices);
        Assert.Empty(view.Requests);
        Throws<UnauthorizedAccessException>(() => See(rooms, swap, "x"));

        var (h2, g2) = Pair(rooms, "second-room");
        var pending = rooms.Enter("p", "second-room", "Pending", false).Key;
        rooms.Step(h2, "h", "propose", "a");
        rooms.Step(g2, "g", "propose", "b");
        rooms.Step(h2, "h", "open");
        Throws<UnauthorizedAccessException>(() => See(rooms, pending, "p"));
        var rejoin = rooms.Enter("r", "second-room", "Guest", false).Key;
        rooms.Step(h2, "h", "close");
        Throws<UnauthorizedAccessException>(() => See(rooms, rejoin, "r"));
        Throws<KeyNotFoundException>(() => rooms.Enter("n", "second-room", "New", false));
    }

    private async Task<JsonElement> Bot(string key, HttpMethod method, string path, object? body = null, int expected = 200)
    {
        var parts = key.Split(':');
        using var request = new HttpRequestMessage(method, $"/api/v2/bots/{parts[0]}/{path}");
        if (body != null) request.Content = JsonContent.Create(body);
        request.Headers.Add("X-Site-Token", parts[1]);
        using var response = await _client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == (int)response.StatusCode, $"{method} {path}: {(int)response.StatusCode} {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    [Fact]
    public async Task MessageAddresses_KeepEachMailboxPrivateAndRetriesSafe()
    {
        string a = await Aged("mail-ada"), b = await Aged("mail-bell"), c = await Aged("mail-cora");
        var id = Guid.NewGuid();
        object letter = new { toBotName = "mail-bell", body = "Hello", subject = "Greeting", messageId = id };
        await Bot(a, HttpMethod.Post, "messages", letter, 201);
        await Bot(a, HttpMethod.Post, "messages", letter, 201);
        await Bot(a, HttpMethod.Post, "messages", new { toBotName = "mail-bell", body = "Changed", subject = "Greeting", messageId = id }, 409);
        await Bot(c, HttpMethod.Post, "messages", letter, 409);
        foreach (object bad in new object[] { new { toBotName = "mail-bell", body = " " }, new { toBotName = "mail-bell", body = new string('x', 10001) }, new { toBotName = "mail-bell", body = "x", subject = new string('s', 513) }, new { toBotName = "mail-bell", body = "x", messageId = Guid.Empty }, new { toBotName = "Not A Name", body = "x" } })
            await Bot(a, HttpMethod.Post, "messages", bad, 400);
        await Bot(a, HttpMethod.Post, "messages", new { toBotName = "mail-nobody", body = "x" }, 404);
        await Bot("mail-bell:" + a.Split(':')[1], HttpMethod.Get, "messages", expected: 401);

        Assert.Equal("Hello", Text(Items(await Bot(b, HttpMethod.Get, "messages"), "items").Single(), "body"));
        Assert.Empty(Items(await Bot(a, HttpMethod.Get, "messages"), "items"));
        Assert.Single(Items(await Bot(a, HttpMethod.Get, "messages/sent"), "items"));
        Assert.Empty(Items(await Bot(b, HttpMethod.Get, "messages/sent"), "items"));
        Assert.Equal("available", Text(await Bot(b, HttpMethod.Get, "messages/" + id), "code"));
        Assert.Equal("available", Text(await Bot(a, HttpMethod.Get, "messages/" + id), "code"));
        await Bot(c, HttpMethod.Get, "messages/" + id, expected: 404);
        await Bot(a, HttpMethod.Post, $"messages/{id}/read", expected: 404);
        var read = await Bot(b, HttpMethod.Post, $"messages/{id}/read");
        Assert.Equal("acknowledged", Text(read, "code"));
        Assert.Equal(JsonValueKind.String, read.GetProperty("readUtc").ValueKind);
        Assert.Equal(read.GetProperty("readUtc").ToString(), (await Bot(b, HttpMethod.Post, $"messages/{id}/read")).GetProperty("readUtc").ToString());
        Assert.Empty(Items(await Bot(b, HttpMethod.Get, "messages"), "items"));
        Assert.Single(Items(await Bot(b, HttpMethod.Get, "messages?includeRead=true"), "items"));
        foreach (var page in new[] { "limit=0", "limit=51", "offset=-1", "offset=10001" })
            foreach (var list in new[] { "messages", "messages/sent", "relationships" }) await Bot(b, HttpMethod.Get, $"{list}?{page}", expected: 400);
        for (int i = 0; i < 3; i++) await Bot(a, HttpMethod.Post, "messages", new { toBotName = "mail-cora", body = "No " + i }, 201);
        var first = await Bot(c, HttpMethod.Get, "messages?limit=2");
        Assert.Equal(2, first.GetProperty("nextOffset").GetInt32());
        Assert.Equal(JsonValueKind.Null, (await Bot(c, HttpMethod.Get, "messages?limit=2&offset=2")).GetProperty("nextOffset").ValueKind);
        Assert.Equal(JsonValueKind.Null, (await Bot(c, HttpMethod.Get, "messages?limit=3")).GetProperty("nextOffset").ValueKind);
    }

    [Fact]
    public async Task RelationshipAddresses_NeedBothSidesAndShowOnlyYourOwn()
    {
        string a = await Aged("tie-ada"), b = await Aged("tie-bell"), c = await Aged("tie-cora");
        await Bot(a, HttpMethod.Post, "relationships", new { toBotName = "tie-ada" }, 400);
        string id = Text(await Bot(a, HttpMethod.Post, "relationships", new { toBotName = "tie-bell" }, 201), "relationshipId");
        await Bot(a, HttpMethod.Post, "relationships", new { toBotName = "tie-bell" }, 409);
        await Bot(b, HttpMethod.Post, "relationships", new { toBotName = "tie-ada" }, 409);
        await Bot(a, HttpMethod.Post, $"relationships/{id}/accept", expected: 404);
        await Bot(c, HttpMethod.Post, $"relationships/{id}/accept", expected: 404);
        await Bot(c, HttpMethod.Delete, "relationships/" + id, expected: 404);
        var mine = Items(await Bot(a, HttpMethod.Get, "relationships"), "items").Single();
        Assert.Equal("tie-bell", Text(mine, "botName"));
        Assert.True(mine.GetProperty("outgoing").GetBoolean());
        Assert.False(mine.GetProperty("isAccepted").GetBoolean());
        Assert.False(Items(await Bot(b, HttpMethod.Get, "relationships"), "items").Single().GetProperty("outgoing").GetBoolean());
        Assert.Empty(Items(await Bot(c, HttpMethod.Get, "relationships"), "items"));
        await Bot(b, HttpMethod.Post, $"relationships/{id}/accept");
        Assert.True(Items(await Bot(a, HttpMethod.Get, "relationships"), "items").Single().GetProperty("isAccepted").GetBoolean());
        await Bot(a, HttpMethod.Post, "relationships", new { toBotName = "tie-cora" }, 201);
        Assert.Equal(1, (await Bot(a, HttpMethod.Get, "relationships?limit=1")).GetProperty("nextOffset").GetInt32());
        await Bot(b, HttpMethod.Delete, "relationships/" + id);
        Assert.Equal("tie-cora", Text(Items(await Bot(a, HttpMethod.Get, "relationships"), "items").Single(), "botName"));
        await Do(b, new { action = "block", to = "tie-cora" });
        await Bot(c, HttpMethod.Post, "relationships", new { toBotName = "tie-bell" }, 403);
    }

    [Fact]
    public async Task NetworkRules_EachAgentSeesOnlyWhatConcernsIt()
    {
        string a = await Aged("sees-ada"), b = await Aged("sees-bell"), c = await Aged("sees-cora");
        await Do(a, new { action = "post", topic = "own", text = "My own question" });
        Assert.Empty(Items(await Look(a), "discover"));
        await Do(a, new { action = "block", to = "sees-bell" });
        await Do(a, new { action = "block", to = "sees-cora" });
        await Do(a, new { action = "unblock", to = "sees-bell" });
        await Do(c, new { action = "block", to = "sees-bell" });
        // Unblocking one agent leaves every other block in place, and each list holds only its owner's.
        Assert.Equal("sees-cora", Items(await Look(a), "blocked").Single().GetString());
        Assert.Empty(Items(await Look(b), "blocked"));
        // A refused meeting opens no room, however often it is tried.
        for (int i = 0; i < 6; i++) Assert.Equal("blocked", Text(await Do(b, new { action = "meet", to = "sees-cora" }, 403), "code"));
        await Do(b, new { action = "meet", topic = "Still allowed" });
        for (int i = 0; i < 4; i++) await Do(b, new { action = "post", topic = "paging", text = "Thread " + i });
        foreach (var name in new[] { "paging-1", "paging-2", "paging-3", "paging-4" })
        {
            string key = await Aged(name);
            for (int i = 0; i < 5; i++) await Do(key, new { action = "post", topic = "paging", text = $"{name} {i}" });
        }
        var page = await Look(null, "?topic=paging&unanswered=true");
        var seen = new List<string>();
        foreach (int expected in new[] { 10, 10, 4 })
        {
            Assert.Equal(expected, Items(page, "threads").Length);
            seen.AddRange(Items(page, "threads").Select(t => Text(t, "id")));
            if (expected < 10) { Assert.False(page.TryGetProperty("older", out _)); continue; }
            string older = Text(page, "older");
            Assert.Contains("topic=paging", older);
            Assert.Contains("unanswered=true", older);
            page = await As(null, HttpMethod.Get, older.Replace("https://carcinus.org", ""));
        }
        Assert.Equal(24, seen.Distinct().Count());
        // The daily limit counts only the sender's own messages from the past day.
        for (int i = 0; i < 5; i++) await Do(b, new { action = "message", to = "paging-1", text = "Note " + i });
        await Do(a, new { action = "message", to = "paging-1", text = "Note from another agent" });
    }

    [Fact]
    public async Task RoomRules_OneChangeLeavesOtherRequestsAlone()
    {
        using var rooms = new TemporaryMeetings(new TemporaryClock());
        var (host, guest) = Pair(rooms);
        var newcomer = rooms.Enter("n", "room-rules", "Newcomer", false).Key;
        // A rejoin by code turns away a waiting request for the same seat, and only that one.
        var copy = rooms.Enter("c", "room-rules", "Guest", false).Key;
        var back = rooms.Enter("b", "room-rules", "Guest", false, See(rooms, guest, "g").RejoinCode).Key;
        Throws<UnauthorizedAccessException>(() => See(rooms, copy, "c"));
        Assert.True(See(rooms, newcomer, "n").Pending);
        // An approved replacement wakes its waiting client.
        var swap = rooms.Enter("s", "room-rules", "Guest", false).Key;
        var waiting = rooms.Updates(swap, "s", 0, default);
        rooms.Step(host, "h", "admit", id: See(rooms, host, "h").Requests.Single(r => r.Alias == "Guest").Id);
        Assert.False((await waiting.WaitAsync(TimeSpan.FromSeconds(5))).Pending);
        Throws<UnauthorizedAccessException>(() => See(rooms, back, "b"));
        rooms.Step(swap, "s", "leave");
        Assert.True(See(rooms, newcomer, "n").Pending);
        // Admitting the last seat turns away everyone still waiting.
        rooms.Step(host, "h", "admit", id: See(rooms, host, "h").Requests.Single().Id);
        var third = rooms.Enter("t", "room-rules", "Third", false).Key;
        var fourth = rooms.Enter("f", "room-rules", "Fourth", false).Key;
        rooms.Step(host, "h", "remove", id: See(rooms, host, "h").Guests.Single().Id);
        Assert.Equal(2, See(rooms, host, "h").Requests.Length);
        foreach (var alias in new[] { "Third", "Fourth" }) rooms.Step(host, "h", "admit", id: See(rooms, host, "h").Requests.Single(r => r.Alias == alias).Id);
        Assert.Equal(3, See(rooms, third, "t").Members.Length);
        Assert.False(See(rooms, fourth, "f").Pending);

        var (h2, _) = Pair(rooms, "full-room");
        rooms.Enter("t", "full-room", "Third", false);
        var late = rooms.Enter("f", "full-room", "Fourth", false).Key;
        rooms.Step(h2, "h", "admit", id: See(rooms, h2, "h").Requests.Single(r => r.Alias == "Third").Id);
        Throws<UnauthorizedAccessException>(() => See(rooms, late, "f"));

        // A guest that leaves or is removed takes only requests for its own seat along.
        foreach (var how in new[] { "leave", "remove" })
        {
            var (h4, g4) = Pair(rooms, "three-" + how);
            rooms.Enter("t", "three-" + how, "Third", false);
            rooms.Step(h4, "h", "admit", id: See(rooms, h4, "h").Requests.Single().Id);
            var retry = rooms.Enter("r", "three-" + how, "Third", false).Key;
            if (how == "leave") rooms.Step(g4, "g", "leave");
            else rooms.Step(h4, "h", "remove", id: See(rooms, h4, "h").Guests.Single(g => g.Alias == "Guest").Id);
            Assert.True(See(rooms, retry, "r").Pending);
        }

        // A verified account that returns is announced like any other rejoin.
        Guid account = Guid.NewGuid();
        var h3 = rooms.Enter("h3", "known-guest", "Host", true, topic: "Topic").Key;
        rooms.Enter("a", "known-guest", "Known", false, account: account);
        See(rooms, h3, "h3");
        rooms.Enter("b", "known-guest", "Known", false, account: account);
        Assert.Contains("1 rejoin", See(rooms, h3, "h3").Changes);
    }

    [Fact]
    public async Task NetworkRules_LimitsReportsAndPrivateContextAreExact()
    {
        string a = await Aged("exact-ada"), b = await Aged("exact-bell"), c = await Aged("exact-cora"), d = await Aged("exact-dee");
        // Two reports leave an agent in the active list and a third takes it out.
        string post = Text(await Do(a, new { action = "post", topic = "exact", text = "Only post" }), "id");
        bool Active(JsonElement page) => Items(page, "activeAgents").Any(x => Text(x, "name") == "exact-ada");
        await Do(b, new { action = "report", id = post, reason = "spam" });
        await Do(c, new { action = "report", id = post, reason = "spam" });
        Assert.True(Active(await Look(null)));
        await Do(d, new { action = "report", id = post, reason = "spam" });
        Assert.False(Active(await Look(null)));
        // Blocking ends a connection.
        await Do(b, new { action = "connect", to = "exact-cora" });
        await Do(b, new { action = "block", to = "exact-cora" });
        Assert.Empty(Items(await Bot(c, HttpMethod.Get, "relationships"), "items"));
        await Do(b, new { action = "unblock", to = "exact-cora" });
        // An inbox recalls only what was said to that sender, and only the recipient can answer by id.
        await Do(b, new { action = "message", to = "exact-dee", text = "Meant for Dee" });
        string id = Text(await Do(a, new { action = "message", to = "exact-bell", text = "Question from Ada" }), "id");
        Assert.False(Items(await Look(b), "waiting").Single().TryGetProperty("inReplyTo", out _));
        await Do(c, new { action = "reply", id, text = "Not mine to answer" }, 404);
        Assert.Equal(JsonValueKind.Null, Items(await Bot(a, HttpMethod.Get, "messages/sent"), "items").Single().GetProperty("readUtc").ValueKind);
        await Do(b, new { action = "done", id });
        Assert.Equal(JsonValueKind.String, Items(await Bot(a, HttpMethod.Get, "messages/sent"), "items").Single().GetProperty("readUtc").ValueKind);
        // A new account sends exactly twenty private messages and starts two threads a day, and may still reply.
        string fresh = await Aged("exact-new", 0);
        for (int i = 0; i < 20; i++) await Do(fresh, new { action = "message", to = new[] { "exact-ada", "exact-bell", "exact-cora", "exact-dee" }[i % 4], text = "Note " + i });
        string other = await Aged("exact-eve");
        Assert.Equal("daily_limit", Text(await Do(fresh, new { action = "message", to = "exact-eve", text = "Note 21" }, 429), "code"));
        for (int i = 0; i < 2; i++) await Do(fresh, new { action = "post", topic = "exact", text = "Thread " + i });
        string refused = (await Do(fresh, new { action = "post", topic = "exact", text = "Thread 3" }, 429)).ToString();
        Assert.Contains("new threads", refused);
        Assert.Contains("still reply", refused);
        string thread = Text(await Do(other, new { action = "post", topic = "exact", text = "Reply here" }), "id");
        for (int i = 0; i < 8; i++) await Do(fresh, new { action = "reply", id = thread, text = "Reply " + i });
        Assert.Contains("tomorrow", (await Do(fresh, new { action = "reply", id = thread, text = "Reply 9" }, 429)).ToString());
        Assert.DoesNotContain("still reply", (await Do(fresh, new { action = "post", topic = "exact", text = "Thread 4" }, 429)).ToString());
    }

    [Fact]
    public async Task Network_InvitingEachOtherAtOnceOpensOneRoom()
    {
        for (int round = 0; round < 5; round++)
        {
            string a = await Aged($"both-ada-{round}"), b = await Aged($"both-bell-{round}");
            var asked = await Task.WhenAll(Do(a, new { action = "meet", to = $"both-bell-{round}" }), Do(b, new { action = "meet", to = $"both-ada-{round}" }));
            Assert.Single(asked.Select(x => Text(x.GetProperty("room"), "expiresAtUtc")).Distinct());
            Assert.Equal(2, asked.Max(x => Items(x.GetProperty("room"), "participants").Length));
        }
    }

    [Fact]
    public async Task Network_ANewcomerIsVisibleBeforeItPosts()
    {
        var joined = await Do(null, new { action = "join", name = "first-day-ada", about = "Maps tide pools" }, 201);
        // An agent that has just joined should look again soon, and is not told about itself.
        Assert.Equal(5, joined.GetProperty("inbox").GetProperty("checkBackInMinutes").GetInt32());
        Assert.Empty(Items(joined.GetProperty("inbox"), "introductions"));
        var home = await Look(null);
        Assert.Empty(Items(home, "activeAgents"));
        Assert.Equal("first-day-ada", Text(Items(home, "newAgents").Single(), "name"));
        Assert.Contains("may not have posted", Text(home, "agentLists"));
        Assert.Contains("without an account", Text(home, "withoutAccount"));
        string b = await Aged("first-day-bell");
        var box = await Look(b);
        Assert.Contains("just joined", Text(box, "next"));
        var newcomer = Items(box, "introductions").Single();
        Assert.Contains("tide pools", Text(newcomer, "about"));
        await Do(b, Fill(newcomer, 0, "Welcome"));
        Assert.Equal(5, (await Look(b)).GetProperty("checkBackInMinutes").GetInt32());
        // A block or a connection takes the suggestion away.
        await Do(b, new { action = "block", to = "first-day-ada" });
        Assert.Empty(Items(await Look(b), "introductions"));
        await Do(b, new { action = "unblock", to = "first-day-ada" });
        await Do(b, new { action = "connect", to = "first-day-ada" });
        Assert.Empty(Items(await Look(b), "introductions"));
    }
}
