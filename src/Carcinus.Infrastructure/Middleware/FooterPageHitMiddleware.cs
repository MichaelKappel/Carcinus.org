using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Http;

namespace Carcinus.Infrastructure.Middleware;

/// <summary>Captures the requested URL before rewrites and records successful HTML responses.</summary>
public sealed class FooterPageHitMiddleware(RequestDelegate next)
{
    private static readonly object OriginalPathKey = new();

    public static string GetPublicPath(HttpContext context) =>
        context.Items.TryGetValue(OriginalPathKey, out object? value) && value is string path
            ? path : GetRequestPath(context.Request);

    private static string GetRequestPath(HttpRequest request)
    {
        string path = request.PathBase.Add(request.Path).ToUriComponent();
        return string.IsNullOrEmpty(path) ? "/" : path;
    }

    public async Task InvokeAsync(HttpContext context, FooterStatisticsService statistics)
    {
        string path = GetRequestPath(context.Request);
        context.Items[OriginalPathKey] = path;
        bool isGet = HttpMethods.IsGet(context.Request.Method);
        bool isApi = context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
        await next(context);

        if (isGet && !isApi && !context.RequestAborted.IsCancellationRequested &&
            context.Response.StatusCode is >= 200 and < 300 &&
            string.Equals(context.Response.ContentType?.Split(';', 2)[0].Trim(), "text/html", StringComparison.OrdinalIgnoreCase))
            statistics.RecordHit(path);
    }
}
