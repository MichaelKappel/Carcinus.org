using System.Text.RegularExpressions;
using Microsoft.Extensions.Primitives;

namespace Carcinus.Endpoints.Middleware;

/// <summary>One id for a request, in the answer and in everything written down about it.</summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        // A caller may bring its own id. Anything that is not plainly an id is not repeated, neither to the caller nor in a log.
        string? sent = context.Request.Headers[HeaderName].FirstOrDefault();
        string id = sent != null && Plain().IsMatch(sent) ? sent : Guid.NewGuid().ToString("N");
        context.TraceIdentifier = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = new StringValues(id);
            return Task.CompletedTask;
        });
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id })) await next(context);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9._-]{1,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Plain();
}
