using Microsoft.AspNetCore.Http;

namespace Carcinus.Infrastructure.Middleware;

public sealed class ContentSecurityPolicyMiddleware
{
    private readonly RequestDelegate _next;

    private const string DefaultPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://errornotifier.com https://www.errornotifier.com; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "img-src 'self' data: https:; " +
        "font-src 'self' https://cdn.jsdelivr.net; " +
        "connect-src 'self' https://errornotifier.com https://www.errornotifier.com; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self';";

    public ContentSecurityPolicyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var csp = context.GetEndpoint()?.Metadata.GetMetadata<CspOptionsMetadata>()?.Policy ?? DefaultPolicy;
            context.Response.Headers.ContentSecurityPolicy = csp;
            return Task.CompletedTask;
        });

        await _next(context);
    }
}

public sealed class CspOptionsMetadata
{
    public string Policy { get; }

    public CspOptionsMetadata(string policy)
    {
        Policy = policy;
    }
}
