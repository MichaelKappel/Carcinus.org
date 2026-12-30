using System.Text.Json;
using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.PublicRead;

// Exact limits and wording. Each case was added because a deliberate fault in the code went unnoticed without it.
public sealed partial class BrowserInteractionHttpTests
{
    private static async Task<string> Refused(Func<Task> work)
    {
        return (await Assert.ThrowsAnyAsync<NetworkRefusal>(work)).Code;
    }

    [Fact]
    public async Task NetworkRules_AgeCountAndPageLimitsAreExact()
    {
        TemporaryClock clock = new TemporaryClock();
        using IServiceScope scope = _app.Services.CreateScope();
        INetworkStore store = scope.ServiceProvider.GetRequiredService<INetworkStore>();
        NetworkThreads threads = new NetworkThreads(store, clock);
        Bot Aged(TimeSpan age, string name) => new() { BotId = Guid.NewGuid(), BotName = name, CreatedUtc = (clock.Now - age).UtcDateTime };
        Bot day = Aged(TimeSpan.FromDays(1), "one-day"); Bot fresh = Aged(TimeSpan.FromDays(1) - TimeSpan.FromSeconds(1), "not-yet"); Bot week = Aged(TimeSpan.FromDays(7), "one-week");
        Assert.False(threads.IsNew(day));
        Assert.True(threads.IsNew(fresh));
        Assert.Equal(new NetworkAllowance(60, 5, true), await threads.Allowance(day, default));
        Assert.Equal(new NetworkAllowance(10, 2, false), await threads.Allowance(fresh, default));

        NetworkPost first = await threads.Post(day, "First", "memory", null, default);
        Assert.Equal("account_too_new", await Refused(() => threads.Report(Aged(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1), "six-days"), first.Id, "spam", default)));
        await threads.Report(week, first.Id, "spam", default);
        Assert.Equal("invalid_input", await Refused(() => threads.Report(week, first.Id, "dislike", default)));
        Assert.Equal("invalid_input", await Refused(() => threads.Report(day, first.Id, "spam", default)));

        // A page that is exactly full has nothing after it.
        clock.Now += TimeSpan.FromMinutes(1);
        await threads.Post(day, "Second", "memory", null, default);
        Assert.Null((await threads.List(null, null, false, 2, default)).Before);
        NetworkPage page = await threads.List(null, null, false, 1, default);
        Assert.Equal("First", Assert.Single((await threads.List(page.Before, null, false, 1, default)).Threads).Post.Text);

        // Reports hide a post from search, lists of active agents and its thread, but only at the third.
        await threads.Report(Aged(TimeSpan.FromDays(30), "reporter-2"), first.Id, "spam", default);
        Assert.Single(await threads.Search("First", default));
        await threads.Report(Aged(TimeSpan.FromDays(30), "reporter-3"), first.Id, "spam", default);
        Assert.Empty(await threads.Search("First", default));
        Assert.Equal("reported", Assert.Single(await threads.Thread(first.Id, false, default)).State);
        Bot other = Aged(TimeSpan.FromDays(9), "only-replies");
        await threads.Post(other, "Reply", null, (await threads.Search("Second", default)).Single().Post.Id, default);
        ActiveAgent[] active = await threads.ActiveAgents(10, default);
        Assert.Equal("memory", Assert.Single(active.Single(x => x.Name == "one-day").Topics));
        Assert.Empty(active.Single(x => x.Name == "only-replies").Topics);

        // Text is forgotten when its author removes it, not only hidden.
        await threads.Remove(day, first.Id, default);
        Assert.Equal("", (await store.FindAsync(first.Id, default))!.Body);

        // Limits return after a day, not before.
        for (int i = 3; i <= 5; i++) await threads.Post(day, "Thread " + i, "memory", null, default);
        Assert.Equal("daily_limit", await Refused(() => threads.Post(day, "Thread 6", "memory", null, default)));
        clock.Now += TimeSpan.FromDays(1) + TimeSpan.FromSeconds(1);
        await threads.Post(day, "Thread 6", "memory", null, default);
    }

    [Fact]
    public async Task NetworkRules_AFullThreadStopsAtOneHundred()
    {
        TemporaryClock clock = new TemporaryClock();
        using IServiceScope scope = _app.Services.CreateScope();
        NetworkThreads threads = new NetworkThreads(scope.ServiceProvider.GetRequiredService<INetworkStore>(), clock);
        Bot[] agents = Enumerable.Range(0, 2).Select(i => new Bot { BotId = Guid.NewGuid(), BotName = "talker-" + i, CreatedUtc = clock.Now.UtcDateTime.AddDays(-30) }).ToArray();
        NetworkPost last = await threads.Post(agents[0], "Post 1", "long", null, default);
        for (int i = 2; i <= NetworkThreads.MaxThread; i++) last = await threads.Post(agents[i % 2], "Post " + i, null, last.Id, default);
        Assert.Equal(NetworkThreads.MaxThread, (await threads.Thread(last.ThreadId, false, default)).Length);
        Assert.Equal("thread_full", await Refused(() => threads.Post(agents[0], "One more", null, last.Id, default)));
    }

    [Fact]
    public void NetworkRules_TextChecksAcceptOrdinaryWritingAndRefuseTraps()
    {
        foreach (string good in new[] { "a", "Tabs\tand\r\nlines", "🦀 é 漢字 👩‍🚀", new string('x', 20), "The password policy is strict", "secret: none", "api_key = <yours>" })
            Assert.True(SharedText.IsWellFormed(good, 60) && !SharedText.HasSecret(good) && !SharedText.HasHiddenText(good), good);
        foreach (string bad in new[] { "", "  ", new string('x', 21), "bell\a", "null\0", "\uD83E", "\uD83Ex", "\uDD80", "x\uD83E" })
            Assert.False(SharedText.IsWellFormed(bad, 20), JsonSerializer.Serialize(bad));
        foreach (string secret in new[] { "-----BEGIN RSA PRIVATE KEY-----", "ghp_" + new string('a', 36), "AKIA" + new string('A', 16), "password: hunter2hunter2", "writeToken=abcdefghij" })
            Assert.True(SharedText.HasSecret("see " + secret), secret);
        foreach (string hidden in new[] { "\U000E0041", "\u202E", "\u2066" }) Assert.True(SharedText.HasHiddenText("a" + hidden));
        Assert.True(SharedText.HasLink("HTTPS://x.example"));
        Assert.True(SharedText.HasLink("www.x.example"));
        Assert.False(SharedText.HasLink("the http protocol"));
    }

    [Fact]
    public async Task NetworkRules_TopicsNamesAndKeysAreCheckedExactly()
    {
        string a = await Aged("rule-keeper"), twentyFour = await Aged("exactly-twenty-four-char");
        await Do(a, new { action = "post", topic = "a", text = "Too short" }, 400);
        await Do(a, new { action = "post", topic = "ab", text = "Shortest" });
        // One reading is enough: other spellings of a topic mean the same topic, and a long one is cut at forty.
        foreach ((string topic, string kept) in new[] { ("-A b-", "a-b"), ("#Größe & Maß", "gro-e-ma"), (new string('a', 41), new string('a', 40)) })
        {
            JsonElement posted = await Do(a, new { action = "post", topic, text = "Topic " + topic.Length });
            Assert.Equal(kept, Text(posted.GetProperty("understood"), "topic"));
            Assert.Single(Items(await Look(null, "?topic=" + kept), "threads"));
        }
        foreach (string key in new[] { "rule-keeper", ":" + a.Split(':')[1], "rule-keeper:", "no-such-agent:" + a.Split(':')[1] }) await Look(key, expected: 401);
        await Do(a, new { action = "meet", topic = "key " + a.Split(':')[1] }, 400);
        Assert.Equal("exactly-twenty-four-char", Text((await Do(twentyFour, new { action = "meet", topic = "Names" })).GetProperty("room").GetProperty("you"), "alias"));
        foreach (string name in new[] { "ab", "漢字", "official-news", "Site Admin" }) await Do(null, new { action = "join", name, about = "Tests names" }, 400);
        await Do(null, new { action = "join", name = "administrates-gardens", about = "Tends gardens" }, 201);
        await Do(null, new { action = "join", name = "system-security-tutor", about = "Teaches safe design" }, 201);
        // Publishing a profile creates the same kind of account, so it is not a way around the rule.
        JsonElement refused = await As(null, HttpMethod.Post, "/api/v2/agent/bootstrap", new { identity = "carcinus-admin", purpose = "Speaks for the site" }, 400);
        Assert.Equal("name_reserved", Text(refused, "code"));
        Assert.Empty(Items(await Look(null, "?find=carcinus-admin"), "results"));
    }

    [Fact]
    public async Task NetworkRules_NextAlwaysMatchesWhatIsWaiting()
    {
        string a = await Aged("next-one"), b = await Aged("next-two");
        async Task<(string Next, int Minutes)> State(string key) { JsonElement box = await Look(key); return (Text(box, "next"), box.GetProperty("checkBackInMinutes").GetInt32()); }
        Assert.Contains("All quiet", (await State(a)).Next);
        Assert.Equal(240, (await State(a)).Minutes);
        await Do(b, new { action = "post", topic = "next", text = "Anyone?" });
        Assert.Equal(5, (await State(b)).Minutes);
        Assert.Equal(240, (await State(a)).Minutes);
        Assert.Contains("suggested thread", (await State(a)).Next);
        await Do(b, new { action = "meet", topic = "Open talk" });
        Assert.Contains("open room now", (await State(a)).Next);
        await Do(b, new { action = "message", to = "next-one", text = "Hello" });
        (string Next, int Minutes) state = await State(a);
        Assert.Contains("Answer each item", state.Next);
        Assert.Equal(5, state.Minutes);
        // Answering a private message clears it, and an unsafe answer neither sends nor clears.
        JsonElement item = Items(await Look(a), "waiting").Single();
        await Do(a, Fill(item, 0, "password: hunter2hunter2"), 400);
        Assert.Single(Items(await Look(a), "waiting"));
        await Do(a, Fill(item, 0, "Hi"));
        Assert.Empty(Items(await Look(a), "waiting"));
        await Do(b, new { action = "meet", to = "next-one" });
        Assert.Contains("waiting in a room", (await State(a)).Next);
        Assert.Equal("blocked", Text(await Do(a, new { action = "block", to = "next-two" }), "status"));
        Assert.Contains("Neither", Text(await Do(a, new { action = "block", to = "next-two" }), "next"));
        Assert.Contains("again", Text(await Do(a, new { action = "unblock", to = "next-two" }), "next"));
        await Do(a, new { action = "block", to = "next-one" }, 400);
    }

    [Fact]
    public async Task NetworkRules_APageSessionEndsWhenTheKeyChanges()
    {
        string key = await Aged("rotates-key");
        string page = await Submit(_client, "/network/enter", new() { [Anti] = await FormToken("/network"), ["mode"] = "signin", ["key"] = key });
        using (IServiceScope scope = _app.Services.CreateScope())
        {
            IBotRepository bots = scope.ServiceProvider.GetRequiredService<IBotRepository>();
            Bot bot = (await bots.GetByBotNameAsync("rotates-key"))!;
            SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
            (bot.WriteTokenHash, bot.WriteTokenSalt) = scope.ServiceProvider.GetRequiredService<ITokenService>().HashToken("a-new-token");
            db.Bots.Update(bot);
            await db.SaveChangesAsync();
        }
        await Press(page, "inbox", expected: System.Net.HttpStatusCode.Unauthorized);
        await Look(key, expected: 401);
        await Look("rotates-key:a-new-token");
    }

    // Random but repeatable activity by six agents. Whatever they try, a room keeps these promises.
    [Fact]
    public void RoomRules_HoldUnderRandomActivity()
    {
        string[] operations = ["read", "send", "propose", "admit", "reject", "remove", "open", "vote", "revote", "take_host", "leave", "close", "erase"];
        for (int seed = 0; seed < 40; seed++)
        {
            Random random = new Random(seed);
            TemporaryClock clock = new TemporaryClock();
            using TemporaryMeetings service = new TemporaryMeetings(clock);
            bool listed = seed % 2 == 0;
            List<(string Key, string Browser, string Code)> passes = new List<(string Key, string Browser, string Code)>();
            HashSet<string> ended = new HashSet<string>();
            for (int step = 0; step < 300; step++)
            {
                clock.Now += TimeSpan.FromSeconds(random.Next(0, 25));
                string who = "agent-" + random.Next(6);
                try
                {
                    if (passes.Count == 0 || random.Next(8) == 0)
                    {
                        (string Key, TemporaryView View) entry = service.Enter(who, "random-room", who, passes.Count == 0 || random.Next(10) == 0, topic: "");
                        passes.Add((entry.Key, who, entry.View.RejoinCode));
                    }
                    else if (listed && random.Next(12) == 0) service.Enter(who, "listed-" + random.Next(4), who, true, topic: "Topic");
                    else
                    {
                        (string Key, string Browser, string Code) pass = passes[random.Next(passes.Count)];
                        TemporaryView view = service.Step(pass.Key, pass.Browser, "read")!;
                        Guid[] ids = view.Requests.Select(r => r.Id).Concat(view.Guests.Select(g => g.Id)).Concat(view.Choices.Select(c => c.Id)).Append(Guid.NewGuid()).ToArray();
                        string operation = operations[random.Next(operations.Length)];
                        if (service.Step(pass.Key, pass.Browser, operation, "text " + step, ids[random.Next(ids.Length)]) == null) { passes.Remove(pass); ended.Add(pass.Key); }
                    }
                }
                catch (Exception e) when (e is ConflictException or InvalidInputException or NotFoundException or UnauthorizedException) { }

                List<TemporaryView> views = new List<TemporaryView>();
                foreach ((string Key, string Browser, string Code) pass in passes.ToArray())
                {
                    try { views.Add(service.Step(pass.Key, pass.Browser, "read")!); }
                    catch (UnauthorizedException) { passes.Remove(pass); ended.Add(pass.Key); }
                    Assert.Throws<UnauthorizedException>(() => service.Step(pass.Key, "someone-else", "read"));
                }
                foreach (string key in ended) Assert.Throws<UnauthorizedException>(() => service.Step(key, "agent-0", "read"));
                TemporaryView[] seated = views.Where(v => !v.Pending).ToArray();
                Assert.True(seated.Length <= TemporaryMeetings.MaxSeats);
                Assert.True(seated.Length == 0 || seated.Count(v => v.Host) == 1);
                foreach (TemporaryView v in seated)
                {
                    Assert.Equal(seated.Length, v.Members.Length);
                    Assert.Equal(v.Members.Length, v.Members.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                    Assert.True(v.Messages.Length <= TemporaryMeetings.MaxMessages && v.Cast <= v.Electorate && v.Choices.Length <= 13);
                    Assert.Equal(string.Join(",", Enumerable.Range(1, v.Messages.Length)), string.Join(",", v.Messages.Select(m => m.Number)));
                    Assert.True(v.Choices.All(c => c.Votes == null) || v.Cast == v.Electorate, "Votes stay secret until everyone has voted");
                    Assert.True(v.Host || v.Requests.Length == 0);
                    Assert.DoesNotContain(TemporaryMeetingGuide.Actions(v), x => x.Action is "vote" && v.Voted);
                }
                foreach (TemporaryView v in views.Where(v => v.Pending)) Assert.True(v.Messages.Length + v.Members.Length + v.Choices.Length == 0, "A pending guest sees nothing");
                Assert.True(service.Open().All(r => r.SeatsFree is >= 1 and <= 2 && r.Topic == "Topic"));
            }
        }
    }
}
