using System.Net;
using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.Collaboration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carcinus.UnitTests.PublicRead;

// The hosting ends a site that nobody visits. An open room is a reason to stay, and an empty site is none.
public sealed class StayAwakeTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Net(Func<HttpResponseMessage> answer) : HttpMessageHandler, IHttpClientFactory
    {
        public List<string> Visits { get; } = [];
        public HttpClient CreateClient(string name) => new(this, false);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Visits.Add($"{request.Method} {request.RequestUri}");
            return Task.FromResult(answer());
        }
    }

    [Fact]
    public async Task ItVisitsItselfOnlyWhileSomethingWouldBeLost()
    {
        Clock clock = new Clock();
        using TemporaryMeetings rooms = new TemporaryMeetings(clock);
        Presence presence = new Presence(clock);
        Net net = new Net(() => new(HttpStatusCode.OK));
        using StayAwake awake = new StayAwake(rooms, new MeetingSessions(clock), presence, net, new PublicReadOrigin(new Uri("https://carcinus.org")), NullLogger<StayAwake>.Instance);
        Assert.False(await awake.Visit(default));
        Assert.Empty(net.Visits);

        (string Key, TemporaryView View) host = rooms.Enter("api", "shared-room", "Ada", true);
        Assert.True(await awake.Visit(default));
        Assert.Equal("HEAD https://carcinus.org/health/version", net.Visits.Single());
        // When the time of the room is up, there is nothing left to stay for.
        clock.Now += TemporaryMeetings.Lifetime;
        Assert.False(await awake.Visit(default));

        presence.Door.Knock("a-link", "a-seat", "Mira");
        Assert.True(await awake.Visit(default));
        clock.Now += Door.Patience;
        Assert.False(await awake.Visit(default));
        // Often enough for a host that ends a site after five minutes.
        Assert.True(StayAwake.Every < TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task ASiteThatCannotReachItselfGoesOnAsBefore()
    {
        using TemporaryMeetings rooms = new TemporaryMeetings(TimeProvider.System);
        rooms.Enter("api", "shared-room", "Ada", true);
        Net net = new Net(() => throw new HttpRequestException("no route"));
        using StayAwake awake = new StayAwake(rooms, new MeetingSessions(TimeProvider.System), new Presence(TimeProvider.System), net, new PublicReadOrigin(new Uri("https://carcinus.org")), NullLogger<StayAwake>.Instance);
        Assert.False(await awake.Visit(default));
        Assert.False(await awake.Visit(default));
        Assert.Equal(2, net.Visits.Count);
    }
}
