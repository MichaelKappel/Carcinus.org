using System.Threading.Channels;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Services;

public enum FooterDatabaseState { Checking, Available, Unavailable }

public sealed record FooterPageStatistics(FooterDatabaseState State, long? RegisteredUsers,
    long? PageHits, DateTimeOffset? CheckedAtUtc, string? DatabaseVersion);

/// <summary>Refreshes a shared database snapshot off the request path and batches page-hit writes.</summary>
public sealed class FooterStatisticsService(IServiceScopeFactory scopeFactory,
    ILogger<FooterStatisticsService> logger) : BackgroundService
{
    internal static readonly TimeSpan SuccessInterval = TimeSpan.FromMinutes(1);
    internal static readonly TimeSpan FailureInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RefreshTimeout = TimeSpan.FromSeconds(10);
    private const int BatchSize = 1000;
    private const int QueueCapacity = 10000;
    private readonly Channel<SiteVisit> _visits = Channel.CreateBounded<SiteVisit>(new BoundedChannelOptions(QueueCapacity)
    {
        SingleReader = true,
        SingleWriter = false,
        FullMode = BoundedChannelFullMode.Wait
    });
    private readonly List<SiteVisit> _pendingBatch = new(BatchSize);
    private long _droppedVisits;
    private Snapshot _snapshot = new(FooterDatabaseState.Checking, null, null);

    private sealed record Snapshot(FooterDatabaseState State, FooterStatisticsCounts? Counts, DateTimeOffset? CheckedAtUtc);

    /// <summary>Returns the latest cached snapshot for the supplied public URL path without accessing SQL.</summary>
    public FooterPageStatistics GetStatistics(string path)
    {
        Snapshot snapshot = Volatile.Read(ref _snapshot);
        if (snapshot.Counts is null)
            return new(snapshot.State, null, null, snapshot.CheckedAtUtc, null);

        return new(snapshot.State, snapshot.Counts.RegisteredUsers,
            path.Length <= 512 ? snapshot.Counts.PageHits.GetValueOrDefault(path) : null,
            snapshot.CheckedAtUtc, snapshot.Counts.DatabaseVersion);
    }

    /// <summary>Buffers one successful HTML GET; never blocks a request on database access.</summary>
    public void RecordHit(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > 512 || path[0] != '/' || path.Contains('?') || path.Contains('#'))
            return;

        if (!_visits.Writer.TryWrite(new SiteVisit
        {
            VisitId = Guid.NewGuid(), Path = path, VisitedUtc = DateTime.UtcNow
        }))
            Interlocked.Increment(ref _droppedVisits);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool succeeded = await RefreshOnceAsync(stoppingToken);
            await Task.Delay(succeeded ? SuccessInterval : FailureInterval, stoppingToken);
        }
    }

    // Only the background worker calls this in production. Kept independently testable.
    internal async Task<bool> RefreshOnceAsync(CancellationToken stoppingToken = default)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(RefreshTimeout);
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            IFooterStatisticsRepository repository = scope.ServiceProvider.GetRequiredService<IFooterStatisticsRepository>();
            while (_pendingBatch.Count < BatchSize && _visits.Reader.TryRead(out SiteVisit? visit))
                _pendingBatch.Add(visit);

            if (_pendingBatch.Count > 0)
            {
                await repository.SaveVisitsAsync(_pendingBatch, timeout.Token);
                _pendingBatch.Clear();
            }

            FooterStatisticsCounts counts = await repository.ReadCountsAsync(timeout.Token);
            Volatile.Write(ref _snapshot, new(FooterDatabaseState.Available, counts, DateTimeOffset.UtcNow));
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _snapshot, new(FooterDatabaseState.Unavailable, null, DateTimeOffset.UtcNow));
            // Do not forward connection strings or raw SQL exception messages to public output or telemetry.
            logger.LogWarning("Footer database refresh failed ({ErrorType}, SQL error {SqlErrorNumber}); retrying in {RetrySeconds} seconds.",
                ex.GetType().Name, DatabaseFailureDetails.GetSqlErrorNumber(ex), FailureInterval.TotalSeconds);
            return false;
        }
        finally
        {
            long dropped = Interlocked.Exchange(ref _droppedVisits, 0);
            if (dropped > 0)
                logger.LogWarning("Footer page-hit buffer was full; {DroppedHits} hits were not recorded.", dropped);
        }
    }
}
