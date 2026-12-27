using System.Text.RegularExpressions;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Middleware;

public sealed partial class AgentContentNegotiationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AgentContentNegotiationMiddleware> _logger;

    private static readonly HashSet<string> KnownAgentPrefixes =
    [
        "ChatGPT", "GPTBot", "Claude", "ClaudeBot", "Anthropic",
        "Google-Extended", "Googlebot", "Applebot",
        "PerplexityBot", "Perplexity",
        "Cohere", "CohereAI",
        "Bytespider", "CCBot",
        "Amazonbot",
        "OmgiliBot", "Omgili",
        string.Concat("Face", "bookBot"), "Meta",
    ];

    private static readonly HashSet<string> KnownContentTypes =
    [
        "text/markdown", "text/plain", "application/json",
        "text/html", "application/ld+json"
    ];

    [GeneratedRegex(@"(bot|spider|crawler|scraper|agent)", RegexOptions.IgnoreCase)]
    private static partial Regex AgentPattern();

    public AgentContentNegotiationMiddleware(RequestDelegate next, ILogger<AgentContentNegotiationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IRateLimiter rateLimiter)
    {
        var userAgent = context.Request.Headers.UserAgent.ToString();

        // Places where agents talk have their own limits. An honest user agent must not leave less there than a browser gets.
        bool limitedElsewhere = RateLimitingMiddleware.IsApp(context.Request.Path) || context.Request.Path.StartsWithSegments("/.well-known") || StructuredErrorResponseMiddleware.IsCollaborationPath(context.Request.Path);
        if (!limitedElsewhere && !string.IsNullOrEmpty(userAgent) && IsAgentRequest(userAgent))
        {
            var agentKey = $"agent:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
            if (!rateLimiter.IsAllowed(agentKey, 60, TimeSpan.FromMinutes(1)))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.RetryAfter = "60";
                return;
            }

            // A user-agent string cannot determine the representation the caller can parse.
            // Respect the original Accept header and avoid logging raw caller-controlled strings.
        }

        if (!string.IsNullOrEmpty(userAgent) && IsAgentRequest(userAgent))
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["X-Agent-Negotiation"] = "heuristic_only";
                return Task.CompletedTask;
            });
        }

        await _next(context);
    }

    public static bool IsAgentRequest(string userAgent)
    {
        if (KnownAgentPrefixes.Any(p => userAgent.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            return true;
        return AgentPattern().IsMatch(userAgent);
    }
}
