using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Middleware;

public sealed class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;

    private static readonly HashSet<string> FixedMethods = ["POST", "PUT", "PATCH", "DELETE"];
    private const int MaxRequests = 20;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public RateLimitingMiddleware(RequestDelegate next, ILogger<RateLimitingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IRateLimiter rateLimiter)
    {
        var method = context.Request.Method;
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var path = context.Request.Path.ToString();

        var isMutating = FixedMethods.Contains(method) || IsExplicitGetMutation(context.Request);

        if (isMutating)
        {
            var key = $"mutate:{ip}";
            var currentCount = rateLimiter.GetCurrentCount(key);
            var remaining = Math.Max(0, MaxRequests - currentCount - 1);
            DateTimeOffset resetAt = DateTimeOffset.UtcNow.Add(Window);

            if (!rateLimiter.IsAllowed(key, MaxRequests, Window))
            {
                _logger.LogWarning("Rate limit exceeded for {Ip} on {Method} {Path}", ip, method, path);
                context.Response.StatusCode = 429;
                context.Response.ContentType = "application/problem+json";

                int retryAfterSeconds = WriteRateLimitHeaders(context.Response, MaxRequests, 0, resetAt, Window, includeRetryAfter: true);

                var error = new ErrorResponse(
                    ErrorCodes.RateLimitExceeded,
                    "Rate Limit Exceeded",
                    $"Too many {method} requests. Limit is {MaxRequests} per minute.",
                    429,
                    $"Wait {retryAfterSeconds} seconds before retrying."
                );

                var json = JsonSerializer.Serialize(error, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                await context.Response.WriteAsync(json);
                return;
            }

            context.Response.OnStarting(() =>
            {
                WriteRateLimitHeaders(context.Response, MaxRequests, remaining, resetAt, Window, includeRetryAfter: false);
                return Task.CompletedTask;
            });
        }

        await _next(context);
    }

    private static bool IsExplicitGetMutation(HttpRequest request)
    {
        if (!HttpMethods.IsGet(request.Method))
            return false;

        string path = request.Path.ToString();

        if (path.Equals("/api/v2/bots/register", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/v2/sites/publish-via-get", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/v2/meetings/start", StringComparison.OrdinalIgnoreCase))
            return true;

        if (path.Equals("/api/ai/memory/propose", StringComparison.OrdinalIgnoreCase) &&
            request.Query.TryGetValue("commit", out var commit) &&
            commit.Any(v => string.Equals(v, "true", StringComparison.OrdinalIgnoreCase)))
            return true;

        return path.StartsWith("/api/v2/meetings/", StringComparison.OrdinalIgnoreCase) &&
               (path.EndsWith("/say", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/join", StringComparison.OrdinalIgnoreCase));
    }

    private static int WriteRateLimitHeaders(HttpResponse response, int limit, int remaining, DateTimeOffset resetAt, TimeSpan window, bool includeRetryAfter)
    {
        int resetAfterSeconds = Math.Max(1, (int)Math.Ceiling((resetAt - DateTimeOffset.UtcNow).TotalSeconds));
        string limitValue = limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string remainingValue = remaining.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string resetUnixValue = resetAt.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        string resetAfterValue = resetAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string policyValue = $"{limitValue};w={(int)window.TotalSeconds}";

        response.Headers["X-RateLimit-Limit"] = limitValue;
        response.Headers["X-RateLimit-Remaining"] = remainingValue;
        response.Headers["X-RateLimit-Reset"] = resetUnixValue;
        response.Headers["RateLimit-Limit"] = limitValue;
        response.Headers["RateLimit-Remaining"] = remainingValue;
        response.Headers["RateLimit-Reset"] = resetAfterValue;
        response.Headers["RateLimit-Policy"] = policyValue;

        if (includeRetryAfter)
            response.Headers.RetryAfter = resetAfterValue;

        return resetAfterSeconds;
    }
}
