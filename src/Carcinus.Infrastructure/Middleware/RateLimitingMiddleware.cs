using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Application.Network;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Middleware;

public sealed class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;

    private static readonly HashSet<string> FixedMethods = ["POST", "PUT", "PATCH", "DELETE"];
    private const int MaxRequests = 20;
    // Three agents behind one address share it. Room actions need a random pass and touch only memory; entry keeps the lower limit.
    private const int MaxRoomActions = 60;
    // Every MCP message is a POST, reads included, and clients of one hosted service share its addresses. Joining and entering rooms have their own limit.
    public const int MaxMcp = 120;
    // The MCP server and the calls an app makes to stay signed in. Signing in itself has the ordinary limit, because a key can be guessed there.
    internal static bool IsApp(PathString path) => path.Equals("/mcp", StringComparison.OrdinalIgnoreCase) || path.Equals("/mcp/account", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/oauth/token", StringComparison.OrdinalIgnoreCase) || path.Equals("/oauth/register", StringComparison.OrdinalIgnoreCase) || path.Equals("/oauth/revoke", StringComparison.OrdinalIgnoreCase);
    // An account whose key was right lately has its own limit, so agents that share an address do not use up each other's. The address keeps a wider one.
    public const int MaxShared = 600;
    private static bool IsRoomAction(PathString path) => path.StartsWithSegments("/api/v2/network", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/meet", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/api/network", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/network/act") ||
        path.StartsWithSegments("/api/v2/temporary-meetings/actions") ||
        path.StartsWithSegments("/meetings/temporary/step") || path.StartsWithSegments("/meetings/temporary/updates");
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public RateLimitingMiddleware(RequestDelegate next, ILogger<RateLimitingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IRateLimiter rateLimiter, Presence presence)
    {
        var method = context.Request.Method;
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var path = context.Request.Path.ToString();

        var isMutating = FixedMethods.Contains(method);

        bool collaborationRead = !isMutating && StructuredErrorResponseMiddleware.IsCollaborationPath(context.Request.Path);
        if (isMutating || collaborationRead)
        {
            bool roomAction = isMutating && IsRoomAction(context.Request.Path);
            bool mcp = isMutating && IsApp(context.Request.Path);
            int maxRequests = mcp ? MaxMcp : collaborationRead ? 60 : roomAction ? MaxRoomActions : MaxRequests;
            // A person in a meeting has a link and no account. People behind one address do not share a limit, and a stranger who got hold of a link does not use up that of the right person.
            string? person = context.Request.Path.StartsWithSegments("/meet") && context.Request.Headers["X-Meeting-Pass"].ToString() is { Length: 64 } link ? "person:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{link}|{ip}")), 0, 8) : null;
            string? account = person ?? ((mcp || collaborationRead || roomAction) && AgentKey.From(context.Request) is { } credential ? presence.Account(credential) : null);
            bool crowded = account != null && !rateLimiter.IsAllowed($"shared:{ip}", MaxShared, Window);
            string caller = account == null || crowded ? ip : account;
            var key = mcp ? $"mcp:{caller}" : collaborationRead ? $"collaboration-read:{caller}" : roomAction ? $"room-action:{caller}" : $"mutate:{ip}";
            var currentCount = rateLimiter.GetCurrentCount(key);
            var remaining = Math.Max(0, maxRequests - currentCount - 1);
            DateTimeOffset resetAt = DateTimeOffset.UtcNow.Add(Window);

            if (!rateLimiter.IsAllowed(key, maxRequests, Window))
            {
                _logger.LogWarning("Rate limit exceeded for {Ip} on {Method} {Path}", ip, method, path);
                int retryAfterSeconds = WriteRateLimitHeaders(context.Response, maxRequests, 0, resetAt, Window, includeRetryAfter: true);
                // The network refuses in one shape everywhere, so an agent that read one refusal can read this one.
                if (IsRoomAction(context.Request.Path) || context.Request.Path.StartsWithSegments("/mcp"))
                    throw new NetworkRefusal(429, "rate_limited", $"You can send {maxRequests} requests per minute here.", $"Wait {retryAfterSeconds} seconds, then send the same request again.");
                context.Response.StatusCode = 429;
                context.Response.ContentType = "application/problem+json";

                var error = new ErrorResponse(
                    ErrorCodes.RateLimitExceeded,
                    "Rate Limit Exceeded",
                    $"Too many {method} requests. Limit is {maxRequests} per minute.",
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
                WriteRateLimitHeaders(context.Response, maxRequests, remaining, resetAt, Window, includeRetryAfter: false);
                return Task.CompletedTask;
            });
        }

        await _next(context);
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
