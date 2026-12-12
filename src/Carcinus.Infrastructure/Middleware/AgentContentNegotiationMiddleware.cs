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
        "Mozilla/5.0 AppleWebKit"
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

        if (!string.IsNullOrEmpty(userAgent) && IsAgentRequest(userAgent))
        {
            var agentKey = $"agent:{userAgent.GetHashCode()}";
            if (!rateLimiter.IsAllowed(agentKey, 60, TimeSpan.FromMinutes(1)))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.RetryAfter = "60";
                return;
            }

            var accept = context.Request.Headers.Accept.ToString();
            if (string.IsNullOrEmpty(accept) || accept.Contains("*/*"))
            {
                context.Request.Headers.Accept = "text/markdown, text/plain, application/json";
            }

            _logger.LogInformation("Agent request detected: {UserAgent}", userAgent);
        }

        if (!string.IsNullOrEmpty(userAgent) && IsAgentRequest(userAgent))
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["X-Agent-Negotiation"] = "true";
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
