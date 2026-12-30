using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Endpoints;
using Carcinus.Endpoints.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class AuditMiddlewareTests
{
    private const string Secret = "the-link-of-a-person";
    private readonly WrittenDown<AuditMiddleware> log = new();
    private readonly Trail trail = new();

    private sealed class Trail : IAuditLogger
    {
        public List<AuditEntry> Entries { get; } = [];
        public bool Down;
        public Task LogAsync(AuditEntry entry, CancellationToken ct = default)
        {
            if (Down) throw new InvalidOperationException("PRIVATE_TEXT");
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }

    private static DefaultHttpContext Request(string method, string path, string? pattern = null)
    {
        DefaultHttpContext context = new DefaultHttpContext();
        (context.Request.Method, context.Request.Path) = (method, path);
        context.Request.Headers.UserAgent = "SomeAgent/1.0";
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.7");
        if (pattern != null) context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse(pattern), 0, null, null));
        return context;
    }

    private Task Pass(DefaultHttpContext context, int status = 200) => new AuditMiddleware(c => { c.Response.StatusCode = status; return Task.CompletedTask; }, log).InvokeAsync(context, trail);

    [Theory]
    [InlineData("GET", 0)]
    [InlineData("HEAD", 0)]
    [InlineData("OPTIONS", 0)]
    [InlineData("POST", 1)]
    [InlineData("PUT", 1)]
    [InlineData("PATCH", 1)]
    [InlineData("DELETE", 1)]
    public async Task Only_what_can_change_something_is_audited_and_every_request_is_written_down(string method, int entries)
    {
        await Pass(Request(method, "/api/v2/bots", "v2/bots"), 201);
        Assert.Equal(entries, trail.Entries.Count);
        Assert.StartsWith($"{method} v2/bots responded 201 in ", Assert.Single(log.Lines).Text);
    }

    [Fact]
    public async Task An_entry_names_the_address_and_the_caller_only_as_far_as_they_are_known()
    {
        await Pass(Request("POST", "/meet/" + Secret, "/meet/{code}"));
        await Pass(Request("POST", "/meet/" + Secret));
        Assert.Equal(["POST /meet/{code}", "POST /meet/..."], trail.Entries.Select(e => e.Action));
        Assert.All(trail.Entries, e => Assert.Equal(("HttpRequest", "unverified", "UnverifiedHttp", "192.0.2.7", null), (e.EntityType, e.ActorId, e.ActorType, e.IpAddress, e.UserAgent)));
        Assert.DoesNotContain(Secret, log.Text);
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/docs", "/docs")]
    [InlineData("/public/ada/", "/public/...")]
    [InlineData("/api/v2/network", "/api/v2/network")]
    [InlineData("/api/v2/meetings/abc/messages", "/api/v2/meetings/...")]
    [InlineData("/a\nfake line", "/?")]
    public void An_address_that_nobody_matched_is_named_by_its_first_words(string path, string expected) => Assert.Equal(expected, Faults.Address(Request("GET", path)));

    // A value that is too long for its column would not be stored, and the entry would be missing.
    [Fact]
    public async Task An_entry_always_fits_into_the_table()
    {
        await Pass(Request("DELETE", "/api/" + new string('a', 40) + "/" + new string('b', 40) + "/c"));
        AuditEntry entry = Assert.Single(trail.Entries);
        Assert.Equal((64, true), (entry.Action.Length, entry.EntityId.Length <= 128));
    }

    [Fact]
    public async Task A_request_succeeds_without_its_entry_and_the_missing_entry_is_reported()
    {
        trail.Down = true;
        await Pass(Request("POST", "/api/v2/bots", "v2/bots"));
        (LogLevel Level, string Text) fault = Assert.Single(log.Lines, l => l.Level == LogLevel.Error);
        Assert.Contains("InvalidOperationException", fault.Text);
        Assert.DoesNotContain("PRIVATE_TEXT", fault.Text);
    }
}
