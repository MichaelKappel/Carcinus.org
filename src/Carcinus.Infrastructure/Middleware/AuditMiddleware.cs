using System.Diagnostics;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Middleware;

public sealed class AuditMiddleware
{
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
        var path = context.Request.Path.ToString();
        var userAgent = context.Request.Headers.UserAgent.ToString();

        await _next(context);

        sw.Stop();

        if (method != "GET")
        {
            try
            {
                await auditLogger.LogAsync(new AuditEntry
                {
                    AuditId = Guid.NewGuid(),
                    EntityType = "HttpRequest",
                    EntityId = $"{method}:{path}",
                    Action = $"{method} {path}",
                    ActorId = userAgent.Length > 256 ? userAgent[..256] : userAgent,
                    ActorType = "UserAgent",
                    IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = userAgent.Length > 512 ? userAgent[..512] : userAgent,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (ObjectDisposedException)
            {
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Audit logging failed for {Method} {Path}", method, path);
            }
        }

        _logger.LogInformation(
            "{Method} {Path} responded {StatusCode} in {ElapsedMs}ms",
            method, path, context.Response.StatusCode, sw.ElapsedMilliseconds);
    }
}
