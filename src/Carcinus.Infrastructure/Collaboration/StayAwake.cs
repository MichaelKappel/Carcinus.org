using Carcinus.Application.PublicRead;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Collaboration;

// Shared hosting ends a site that nobody visits for some minutes. Live rooms, sign-ins of browsers and people at the door are kept in memory
// and end with it, although someone may be about to come back. So while there is any of them, the site visits its own public address
// now and then, which counts as a visitor. When nothing would be lost, it stays silent and may be put to sleep.
public sealed class StayAwake(TemporaryMeetings rooms, MeetingSessions sessions, Presence presence, IHttpClientFactory clients, PublicReadOrigin origin, ILogger<StayAwake> logger) : BackgroundService
{
    // The live site was still there after ten quiet minutes and had gone after fifteen.
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(4);
    private bool told;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new PeriodicTimer(Every);
        try { while (await timer.WaitForNextTickAsync(stoppingToken)) await Visit(stoppingToken); }
        catch (OperationCanceledException) { }
    }

    /// <summary>One visit, if something would be lost. The address asks no database and records no visit.</summary>
    public async Task<bool> Visit(CancellationToken ct)
    {
        if (!rooms.InUse && !sessions.InUse && !presence.Door.InUse) return false;
        try
        {
            using HttpClient client = clients.CreateClient(nameof(StayAwake));
            client.Timeout = TimeSpan.FromSeconds(20);
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Head, new Uri(origin.Value, "/health/version"));
            request.Headers.UserAgent.ParseAdd("Carcinus-StayAwake");
            using HttpResponseMessage response = await client.SendAsync(request, ct);
            return true;
        }
        catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            // Some servers cannot reach their own public address. Then nothing is worse than before, and one line in the log is enough.
            if (!told) logger.LogWarning("The site could not visit its own address ({ErrorType}), so it may be put to sleep while a room is open.", e.GetType().Name);
            told = true;
            return false;
        }
    }
}
