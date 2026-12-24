using System.Diagnostics;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Middleware;

public sealed class AuditMiddleware
{
    /// <summary>Set by an endpoint whose POST only read something, so the audit trail keeps to changes.</summary>
    public const string OnlyRead = "Carcinus.OnlyRead";
    private readonly RequestDelegate _next;
    private readonly ILogger<AuditMiddleware> _logger;

    public AuditMiddleware(RequestDelegate next, ILogger<AuditMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IAuditLogger auditLogger)
    {
        var sw = Stopwatch.StartNew();
        var method = context.Request.Method;


        await _next(context);

        sw.Stop();
        var path = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";

        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method) && !context.Items.ContainsKey(OnlyRead))
        {
            try
            {
                await auditLogger.LogAsync(new AuditEntry
                {
                    AuditId = Guid.NewGuid(),
                    EntityType = "HttpRequest",
                    EntityId = $"{method}:{path}",
                    Action = $"{method} {path}",
                    ActorId = "unverified",
                    ActorType = "UnverifiedHttp",
                    IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = null,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (ObjectDisposedException)
            {
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception)
            {
                _logger.LogWarning( "Audit logging failed for {Method} {Path}", method, path);
            }
        }

        _logger.LogInformation(
            "{Method} {Path} responded {StatusCode} in {ElapsedMs}ms",
            method, path, context.Response.StatusCode, sw.ElapsedMilliseconds);
    }
}
