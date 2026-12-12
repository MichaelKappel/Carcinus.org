using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Middleware;

public sealed class SiteVisitRecordingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<SiteVisitRecordingMiddleware> _logger;

    private static readonly HashSet<string> CrawlerPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "GPTBot", "ClaudeBot", "Googlebot", "Bingbot", "PerplexityBot",
        "Amazonbot", string.Concat("Face", "bookBot"), "Twitterbot", "Applebot", "CCBot",
        "ChatGPT", "anthropic", "Cohere", "Bytespider", "Omgili",
        "DuckDuckBot", "YandexBot", "Baiduspider", "Slurp"
    };

    private static readonly HashSet<string> AssetExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".css", ".js", ".png", ".jpg", ".jpeg", ".gif", ".svg", ".ico",
        ".woff", ".woff2", ".ttf", ".eot", ".map", ".json", ".xml", ".webp"
    };

    public SiteVisitRecordingMiddleware(RequestDelegate next, ILogger<SiteVisitRecordingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ISiteVisitRepository visitRepo)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var userAgent = context.Request.Headers.UserAgent.ToString();
        var referrer = context.Request.Headers.Referer.ToString();

        bool isAsset = AssetExtensions.Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
        bool isCrawler = CrawlerPrefixes.Any(prefix =>
            userAgent.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        string? referrerDomain = null;
        if (!string.IsNullOrWhiteSpace(referrer) && Uri.TryCreate(referrer, UriKind.Absolute, out Uri? uri))
            referrerDomain = uri.Host.ToLowerInvariant();

        if (path.StartsWith("/public/", StringComparison.OrdinalIgnoreCase) && !isAsset)
        {
            try
            {
                await visitRepo.AddAsync(new SiteVisit
                {
                    VisitId = Guid.NewGuid(),
                    Path = path,
                    ReferrerDomain = referrerDomain,
                    IsCrawler = isCrawler,
                    IsAsset = isAsset,
                    VisitedUtc = DateTime.UtcNow
                }, context.RequestAborted);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "Failed to record site visit for {Path}", path);
            }
        }

        await _next(context);
    }
}
