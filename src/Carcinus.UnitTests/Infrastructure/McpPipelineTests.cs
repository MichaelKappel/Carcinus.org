using Carcinus.Application.Network;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carcinus.UnitTests.Infrastructure;

// What an MCP call meets before it reaches the server. MCP sends every read as a POST, and its clients name themselves as agents.
public sealed class McpPipelineTests
{
    private sealed class Trail : IAuditLogger
    {
        public int Entries;
        public Task LogAsync(AuditEntry entry, CancellationToken ct = default) { Entries++; return Task.CompletedTask; }
    }

    private static DefaultHttpContext Post(string path, string? agent = null)
    {
        DefaultHttpContext context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        context.Request.Method = "POST";
        context.Request.Path = path;
        if (agent != null) context.Request.Headers.UserAgent = agent;
        return context;
    }

    [Fact]
    public async Task ReadsSentAsPostLeaveNoAuditEntryAndChangesDo()
    {
        Trail trail = new Trail();
        await new AuditMiddleware(c => { c.Items[AuditMiddleware.OnlyRead] = true; return Task.CompletedTask; }, NullLogger<AuditMiddleware>.Instance).InvokeAsync(Post("/mcp"), trail);
        Assert.Equal(0, trail.Entries);
        await new AuditMiddleware(_ => Task.CompletedTask, NullLogger<AuditMiddleware>.Instance).InvokeAsync(Post("/mcp"), trail);
        Assert.Equal(1, trail.Entries);
    }

    [Fact]
    public async Task AnHonestAgentNameDoesNotLowerTheLimitWhereAgentsTalk()
    {
        using InMemoryRateLimiter limiter = new InMemoryRateLimiter();
        async Task<int> Passed(string path, string method, int attempts)
        {
            int passed = 0;
            RateLimitingMiddleware limits = new RateLimitingMiddleware(_ => { passed++; return Task.CompletedTask; }, NullLogger<RateLimitingMiddleware>.Instance);
            AgentContentNegotiationMiddleware names = new AgentContentNegotiationMiddleware(c => limits.InvokeAsync(c, limiter, new Presence(TimeProvider.System)), NullLogger<AgentContentNegotiationMiddleware>.Instance);
            for (int i = 0; i < attempts; i++)
            {
                DefaultHttpContext context = Post(path, "Claude-User");
                context.Request.Method = method;
                try { await names.InvokeAsync(context, limiter); }
                catch (NetworkRefusal e) { Assert.Equal((429, "rate_limited"), (e.Status, e.Code)); }
            }
            return passed;
        }
        Assert.Equal(RateLimitingMiddleware.MaxMcp, await Passed("/mcp", "POST", RateLimitingMiddleware.MaxMcp + 5));
        Assert.Equal(60, await Passed("/api/v2/network", "GET", 65));
        Assert.Equal(60, await Passed("/api/v2/network", "POST", 65));
        Assert.Equal(60, await Passed("/ai-sites", "GET", 65));
    }
}
