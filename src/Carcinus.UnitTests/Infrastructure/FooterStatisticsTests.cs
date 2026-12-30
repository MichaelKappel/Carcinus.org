using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class FooterStatisticsTests : IDisposable
{
    private readonly TestRepository _repository = new();
    private readonly Clock _clock = new();
    private readonly ServiceProvider _provider;
    private readonly FooterStatisticsService _service;

    public FooterStatisticsTests()
    {
        _provider = new ServiceCollection()
            .AddSingleton<IFooterStatisticsRepository>(_repository)
            .BuildServiceProvider();
        _service = new FooterStatisticsService(_provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<FooterStatisticsService>.Instance, _clock);
    }

    [Fact]
    public void RunningSiteVersionUsesThreeNumericComponents()
    {
        Assert.Matches(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$", Carcinus.Web.SiteRelease.Version);
        Assert.Matches(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$",
            Carcinus.Infrastructure.Persistence.DatabaseSchemaVersion.CurrentVersion);
    }

    [Fact]
    public async Task CachedReadsAndHitRecordingDoNotQueryDatabasePerRequest()
    {
        Assert.Equal(FooterDatabaseState.Checking, _service.GetStatistics("/").State);
        Assert.True(await _service.RefreshOnceAsync());

        for (int i = 0; i < 100; i++)
        {
            _service.RecordHit("/docs");
            Assert.Equal(FooterDatabaseState.Available, _service.GetStatistics("/docs").State);
        }

        Assert.Equal((1, 1), (_repository.ReadCalls, _repository.CountCalls));
        Assert.Empty(_repository.Visits);
        Assert.True(await _service.RefreshOnceAsync());
        Assert.Equal(2, _repository.ReadCalls);
        Assert.Equal(100, _repository.Visits.Count);
        Assert.Equal(100L, _service.GetStatistics("/docs").PageHits);
        Assert.Equal(42L, _service.GetStatistics("/docs").RegisteredUsers);
        Assert.Equal("1.0.0", _service.GetStatistics("/docs").DatabaseVersion);
        Assert.Equal(0L, _service.GetStatistics("/other").PageHits);
    }

    // The table of visits only grows, and counting it every minute would take longer every month.
    [Fact]
    public async Task TheWholeTableIsCountedOnceAnHourAndNewVisitsAreAddedInBetween()
    {
        _repository.Visits[Guid.NewGuid()] = new SiteVisit { Path = "/docs" };
        for (int minute = 0; minute < 60; minute++)
        {
            _service.RecordHit("/docs");
            Assert.True(await _service.RefreshOnceAsync());
            Assert.Equal(minute + 2, _service.GetStatistics("/docs").PageHits);
            _clock.Now += TimeSpan.FromMinutes(1);
        }
        Assert.Equal(1, _repository.CountCalls);
        // Another process stored a visit of its own.
        _repository.Visits[Guid.NewGuid()] = new SiteVisit { Path = "/docs" };
        Assert.True(await _service.RefreshOnceAsync());
        Assert.Equal((2, 62L), (_repository.CountCalls, _service.GetStatistics("/docs").PageHits));
    }

    [Fact]
    public async Task DatabaseFailureHidesStaleCountsAndNextSuccessRestoresThem()
    {
        Assert.True(await _service.RefreshOnceAsync());
        _repository.FailReads = true;
        Assert.False(await _service.RefreshOnceAsync());
        FooterPageStatistics down = _service.GetStatistics("/");
        Assert.Equal(FooterDatabaseState.Unavailable, down.State);
        Assert.Null(down.RegisteredUsers);
        Assert.Null(down.PageHits);
        Assert.Null(down.DatabaseVersion);
        _service.RecordHit("/");
        _repository.FailReads = false;
        _repository.DatabaseVersion = "2.0.0";
        Assert.True(await _service.RefreshOnceAsync());
        Assert.Equal(FooterDatabaseState.Available, _service.GetStatistics("/").State);
        Assert.Equal(1L, _service.GetStatistics("/").PageHits);
        Assert.Equal("2.0.0", _service.GetStatistics("/").DatabaseVersion);
        Assert.Equal(TimeSpan.FromMinutes(1), FooterStatisticsService.SuccessInterval);
        Assert.Equal(TimeSpan.FromSeconds(15), FooterStatisticsService.FailureInterval);
    }

    [Fact]
    public async Task FailedWriteIsRetriedWithSameVisitIdsWithoutDoubleCounting()
    {
        _service.RecordHit("/docs");
        _repository.FailAfterCommit = true;
        Assert.False(await _service.RefreshOnceAsync());
        Assert.Equal(FooterDatabaseState.Unavailable, _service.GetStatistics("/docs").State);
        _repository.FailAfterCommit = false;
        _service.RecordHit("/docs");
        Assert.True(await _service.RefreshOnceAsync());
        Assert.Equal(2L, _service.GetStatistics("/docs").PageHits);
        Assert.Equal(2, _repository.Visits.Count);
    }

    [Fact]
    public async Task PublicPathIsCapturedBeforeRewriteAndQueryStringsShareOneCount()
    {
        FooterPageHitMiddleware middleware = new(context =>
        {
            context.Request.Path = "/Home/Docs";
            Assert.Equal("/app/docs", FooterPageHitMiddleware.GetPublicPath(context));
            context.Response.ContentType = "text/html; charset=utf-8";
            return Task.CompletedTask;
        });

        foreach (string query in new[] { "?utm_source=a", "?token=not-a-real-secret", "" })
        {
            DefaultHttpContext context = new();
            context.Request.Method = "GET";
            context.Request.PathBase = "/app";
            context.Request.Path = "/docs";
            context.Request.QueryString = new QueryString(query);
            await middleware.InvokeAsync(context, _service);
        }

        Assert.True(await _service.RefreshOnceAsync());
        Assert.Equal(3L, _service.GetStatistics("/app/docs").PageHits);
        Assert.Equal(0L, _service.GetStatistics("/Home/Docs").PageHits);
        Assert.All(_repository.Visits.Values, visit => Assert.Equal("/app/docs", visit.Path));
    }

    [Theory]
    [InlineData("HEAD", 200, "text/html")]
    [InlineData("POST", 200, "text/html")]
    [InlineData("GET", 302, "text/html")]
    [InlineData("GET", 404, "text/html")]
    [InlineData("GET", 500, "text/html")]
    [InlineData("GET", 200, "application/json")]
    [InlineData("GET", 200, "text/css")]
    public async Task NonPageRequestsDoNotCount(string method, int status, string contentType)
    {
        FooterPageHitMiddleware middleware = new(context =>
        {
            context.Response.StatusCode = status;
            context.Response.ContentType = contentType;
            return Task.CompletedTask;
        });
        DefaultHttpContext context = new();
        context.Request.Method = method;
        context.Request.Path = "/docs";
        await middleware.InvokeAsync(context, _service);
        Assert.True(await _service.RefreshOnceAsync());
        Assert.Empty(_repository.Visits);
    }

    [Fact]
    public async Task ApiHtmlDoesNotCountAsPageHit()
    {
        FooterPageHitMiddleware middleware = new(context =>
        {
            context.Response.ContentType = "text/html";
            return Task.CompletedTask;
        });
        DefaultHttpContext context = new();
        context.Request.Method = "GET";
        context.Request.Path = "/api/preview";
        await middleware.InvokeAsync(context, _service);
        Assert.True(await _service.RefreshOnceAsync());
        Assert.Empty(_repository.Visits);
    }

    [Fact]
    public async Task AliasesAndCaseRemainSeparateAndInvalidPathsAreNotStored()
    {
        _service.RecordHit("/docs");
        _service.RecordHit("/Docs");
        _service.RecordHit("/documentation");
        _service.RecordHit("/docs?token=ignored");
        _service.RecordHit("/" + new string('a', 512));
        Assert.True(await _service.RefreshOnceAsync());
        Assert.Equal(1L, _service.GetStatistics("/docs").PageHits);
        Assert.Equal(1L, _service.GetStatistics("/Docs").PageHits);
        Assert.Equal(1L, _service.GetStatistics("/documentation").PageHits);
        Assert.Equal(3, _repository.Visits.Count);
        Assert.Null(_service.GetStatistics("/" + new string('a', 512)).PageHits);
    }

    public void Dispose()
    {
        _service.Dispose();
        _provider.Dispose();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestRepository : IFooterStatisticsRepository
    {
        public int ReadCalls { get; private set; }
        public int CountCalls { get; private set; }
        public bool FailReads { get; set; }
        public string DatabaseVersion { get; set; } = "1.0.0";
        public bool FailAfterCommit { get; set; }
        public Dictionary<Guid, SiteVisit> Visits { get; } = new();

        public Task SaveVisitsAsync(IReadOnlyList<SiteVisit> visits, CancellationToken ct)
        {
            foreach (SiteVisit visit in visits) Visits.TryAdd(visit.VisitId, visit);
            return FailAfterCommit ? throw new InvalidOperationException("Simulated lost commit acknowledgement") : Task.CompletedTask;
        }

        public Task<FooterStatisticsCounts> ReadCountsAsync(CancellationToken ct)
        {
            ReadCalls++;
            return FailReads ? throw new InvalidOperationException("Simulated database outage") : Task.FromResult(new FooterStatisticsCounts(42, DatabaseVersion));
        }

        public Task<IReadOnlyDictionary<string, long>> CountVisitsAsync(CancellationToken ct)
        {
            CountCalls++;
            return Task.FromResult<IReadOnlyDictionary<string, long>>(Visits.Values.GroupBy(v => v.Path, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.LongCount(), StringComparer.Ordinal));
        }
    }
}
