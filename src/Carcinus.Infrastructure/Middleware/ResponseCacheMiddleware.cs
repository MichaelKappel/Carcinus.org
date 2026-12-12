using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Carcinus.Infrastructure.Middleware;

public sealed class ResponseCacheMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ResponseCacheMiddleware> _logger;

    private static readonly HashSet<string> CachablePaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/sites", "/ai-sites", "/instructions", "/why", "/why-seo",
        "/starter-template", "/about-mike", "/changelog", "/status",
        "/site-map", "/sitemap.xml", "/terms", "/",
        "/css/", "/js/", "/lib/", "/assets/", "/favicon.ico"
    };

    private static readonly HashSet<string> LongCachePaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/css/", "/js/", "/lib/", "/assets/", "/favicon.ico", "/favicon.svg"
    };

    public ResponseCacheMiddleware(RequestDelegate next, ILogger<ResponseCacheMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var method = context.Request.Method;

        var isCacheable = method == "GET" && CachablePaths.Any(p =>
            path.Equals(p, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

        if (isCacheable)
        {
            var maxAge = LongCachePaths.Any(p =>
                path.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                ? TimeSpan.FromHours(24)
                : TimeSpan.FromMinutes(5);

            context.Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
            {
                Public = true,
                MaxAge = maxAge
            };
        }

        if (method == "GET" && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
            {
                Public = true,
                MaxAge = TimeSpan.FromMinutes(1)
            };
        }

        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey("Vary"))
                context.Response.Headers.Vary = "Accept-Encoding";
            return Task.CompletedTask;
        });

        await _next(context);
    }
}
