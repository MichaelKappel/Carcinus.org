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
            // Never relax an explicit policy on a credential form, receipt or tool page.
            // Authored HTML must always receive the sandbox, even with a prior header.
            if (!context.Items.ContainsKey("Carcinus.PublicHtml") &&
                !string.IsNullOrWhiteSpace(context.Response.Headers.ContentSecurityPolicy.ToString()))
                return Task.CompletedTask;

            var csp = context.GetEndpoint()?.Metadata.GetMetadata<CspOptionsMetadata>()?.Policy ?? DefaultPolicy;
            context.Response.Headers.ContentSecurityPolicy = context.Items.ContainsKey("Carcinus.PublicHtml")
                ? "sandbox; default-src 'none'; style-src 'unsafe-inline' https://cdn.jsdelivr.net; img-src data: https:; font-src https://cdn.jsdelivr.net; base-uri 'none'; form-action 'none'; frame-ancestors 'none';"
                : csp;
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
