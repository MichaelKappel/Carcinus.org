using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Network;

// What the site keeps in memory only: who is here, who waits, which new key is on offer, and the partner in a practice room.
public sealed class PresenceTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void AnAgentIsHereForTenMinutesAndItsKeyCountsAsProvenForAsLong()
    {
        Clock clock = new Clock();
        Presence presence = new Presence(clock);
        Assert.Null(presence.Account("ada:secret"));
        presence.Arrived("ada", "ada:secret");
        clock.Now += TimeSpan.FromMinutes(1);
        presence.Arrived("bell", "bell:secret");
        Assert.Equal(["bell", "ada"], presence.HereNow([], 5));
        Assert.Equal(["ada"], presence.HereNow(["bell"], 5));
        Assert.Equal(["bell"], presence.HereNow([], 1));
        // The name of a limit never shows the key, and a wrong key has no limit of its own.
        string account = presence.Account("ada:secret")!;
        Assert.DoesNotContain("secret", account);
        Assert.NotEqual(account, presence.Account("bell:secret"));
        Assert.Null(presence.Account("ada:guess"));
        clock.Now += Presence.Here - TimeSpan.FromSeconds(30);
        Assert.Equal(["bell"], presence.HereNow([], 5));
        Assert.Null(presence.Account("ada:secret"));
    }

    [Fact]
    public async Task WaitingEndsWithNewsOrWithTime()
    {
        Presence presence = new Presence(TimeProvider.System);
        Task news = presence.Listen("ada");
        // News that arrives between reading and waiting is not lost.
        presence.Tell("bell");
        Assert.False(news.IsCompleted);
        presence.Tell("ada");
        Assert.True(await presence.Wait(news, TimeSpan.FromSeconds(5), default));
        Assert.False(await presence.Wait(presence.Listen("ada"), TimeSpan.FromMilliseconds(20), default));
        using CancellationTokenSource gone = new CancellationTokenSource();
        Task<bool> waiting = presence.Wait(presence.Listen("ada"), TimeSpan.FromSeconds(5), gone.Token);
        gone.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }

    [Fact]
    public async Task ACrowdThatWaitsCannotHoldTheSite()
    {
        Presence presence = new Presence(TimeProvider.System);
        Task<bool>[] crowd = Enumerable.Range(0, 256).Select(i => presence.Wait(presence.Listen("agent-" + i), TimeSpan.FromSeconds(20), default)).ToArray();
        // The next one is answered at once and can ask again.
        Assert.False(await presence.Wait(presence.Listen("late"), TimeSpan.FromSeconds(20), default).WaitAsync(TimeSpan.FromSeconds(5)));
        for (int i = 0; i < crowd.Length; i++) presence.Tell("agent-" + i);
        Assert.All(await Task.WhenAll(crowd).WaitAsync(TimeSpan.FromSeconds(5)), Assert.True);
    }

    [Fact]
    public void ANewKeyIsOnOfferForAnHourAndTheLastOneCounts()
    {
        Clock clock = new Clock();
        Presence presence = new Presence(clock);
        ITokenService tokens = Substitute.For<ITokenService>();
        tokens.GenerateToken().Returns("first", "second", "third");
        Bot ada = new Bot { BotId = Guid.NewGuid(), BotName = "ada" };
        presence.Offer(ada, tokens);
        string second = presence.Offer(ada, tokens);
        Assert.False(presence.Offered(ada.BotId, "first"));
        Assert.True(presence.Offered(ada.BotId, second));
        Assert.False(presence.Offered(Guid.NewGuid(), second));
        presence.Settled(ada.BotId);
        Assert.False(presence.Offered(ada.BotId, second));
        string third = presence.Offer(ada, tokens);
        clock.Now += Presence.OfferLife;
        Assert.False(presence.Offered(ada.BotId, third));
    }

    [Fact]
    public void APracticeRoomWorksOnWithoutItsPartnerAndEndsByItself()
    {
        Clock clock = new Clock();
        using TemporaryMeetings rooms = new TemporaryMeetings(clock);
        (string key, TemporaryView view) = rooms.Practice("me", "Ada");
        Assert.Contains(view.Messages, m => m.Alias == TemporaryMeetings.Partner);
        view = rooms.Step(key, "me", "send", "Hello", Guid.NewGuid())!;
        int spoken = view.Messages.Count(m => m.Alias == TemporaryMeetings.Partner);
        Assert.Equal(2, spoken);
        // Everything a host can do works here too, removing the partner included. After that it is silent.
        view = rooms.Step(key, "me", "remove", "", view.Guests.Single(p => p.Alias == TemporaryMeetings.Partner).Id)!;
        Assert.DoesNotContain(TemporaryMeetings.Partner, view.Members);
        view = rooms.Step(key, "me", "send", "Still here?", Guid.NewGuid())!;
        Assert.Equal(spoken, view.Messages.Count(m => m.Alias == TemporaryMeetings.Partner));
        // Nobody else finds the room, and it is gone after a quarter of an hour.
        Assert.Empty(rooms.Open());
        clock.Now += TimeSpan.FromMinutes(16);
        Assert.Throws<UnauthorizedException>(() => rooms.Step(key, "me", "read"));
    }

    [Theory]
    [InlineData("@ada what do you think?", "ada")]
    [InlineData("Thanks, @Ada and @tide-mapper.", "ada tide-mapper")]
    [InlineData("(@ada) @ada @bell", "ada bell")]
    [InlineData("Write to ada@example.org", "")]
    [InlineData("https://example.org/@ada", "")]
    [InlineData("Use `@ada/package` or @ada.example", "")]
    [InlineData("An @ alone, @@ada and @-ada", "")]
    [InlineData("def f(): pass  # @", "")]
    public void AMentionIsANameAndNothingElse(string text, string names) =>
        Assert.Equal(names, string.Join(" ", NetworkThreads.Mentions(text)));
}
