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

/// <summary>Keeps what the footer shows in memory, and stores page visits in batches. No request waits for the database.</summary>
public sealed class FooterStatisticsService(IServiceScopeFactory scopeFactory, ILogger<FooterStatisticsService> logger, TimeProvider clock) : BackgroundService
{
    internal static readonly TimeSpan SuccessInterval = TimeSpan.FromMinutes(1);
    internal static readonly TimeSpan FailureInterval = TimeSpan.FromSeconds(15);
    // Counting the whole table takes longer every month. In between, what is stored is added to the last count.
    internal static readonly TimeSpan CountInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan RefreshTimeout = TimeSpan.FromSeconds(10), CountTimeout = TimeSpan.FromSeconds(60);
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
    private DateTimeOffset? _countedAt;
    private IReadOnlyDictionary<string, long> _hits = new Dictionary<string, long>();
    private Snapshot _snapshot = new(FooterDatabaseState.Checking, null, null, null);

    private sealed record Snapshot(FooterDatabaseState State, FooterStatisticsCounts? Counts, IReadOnlyDictionary<string, long>? Hits, DateTimeOffset? CheckedAtUtc);

    /// <summary>Returns the latest cached snapshot for the supplied public URL path without accessing SQL.</summary>
    public FooterPageStatistics GetStatistics(string path)
    {
        Snapshot snapshot = Volatile.Read(ref _snapshot);
        return new(snapshot.State, snapshot.Counts?.RegisteredUsers, path.Length <= 512 && snapshot.Hits is { } hits ? hits.GetValueOrDefault(path) : null, snapshot.CheckedAtUtc, snapshot.Counts?.DatabaseVersion);
    }

    /// <summary>Buffers one successful HTML GET; never blocks a request on database access.</summary>
    public void RecordHit(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > 512 || path[0] != '/' || path.Contains('?') || path.Contains('#'))
            return;

        if (!_visits.Writer.TryWrite(new SiteVisit
        {
            VisitId = Guid.NewGuid(), Path = path, VisitedUtc = clock.GetUtcNow().UtcDateTime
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
        bool countAll = _countedAt is not { } last || clock.GetUtcNow() - last >= CountInterval;
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(countAll ? CountTimeout : RefreshTimeout);
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            IFooterStatisticsRepository repository = scope.ServiceProvider.GetRequiredService<IFooterStatisticsRepository>();
            while (_pendingBatch.Count < BatchSize && _visits.Reader.TryRead(out SiteVisit? visit))
                _pendingBatch.Add(visit);

            await repository.SaveVisitsAsync(_pendingBatch, timeout.Token);
            if (countAll)
            {
                _hits = await repository.CountVisitsAsync(timeout.Token);
                _countedAt = clock.GetUtcNow();
            }
            else if (_pendingBatch.Count > 0) _hits = Added(_hits, _pendingBatch);
            _pendingBatch.Clear();

            FooterStatisticsCounts counts = await repository.ReadCountsAsync(timeout.Token);
            Volatile.Write(ref _snapshot, new(FooterDatabaseState.Available, counts, _hits, clock.GetUtcNow()));
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            // Nobody knows how far it came, so everything is counted again.
            _countedAt = null;
            Volatile.Write(ref _snapshot, new(FooterDatabaseState.Unavailable, null, null, clock.GetUtcNow()));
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

    // Requests read the old counts meanwhile, so these are new ones.
    private static Dictionary<string, long> Added(IReadOnlyDictionary<string, long> hits, List<SiteVisit> visits)
    {
        Dictionary<string, long> sum = new Dictionary<string, long>(hits, StringComparer.Ordinal);
        foreach (SiteVisit visit in visits) sum[visit.Path] = sum.GetValueOrDefault(visit.Path) + 1;
        return sum;
    }
}
