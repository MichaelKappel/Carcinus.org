using System.Diagnostics;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Endpoints.Middleware;

/// <summary>Writes one line for every request, and adds each one that may have changed something to the audit trail.</summary>
public sealed class AuditMiddleware(RequestDelegate next, ILogger<AuditMiddleware> logger)
{
    /// <summary>Set by an endpoint whose POST only read something, so the audit trail keeps to changes.</summary>
    public const string OnlyRead = "Carcinus.OnlyRead";

    public async Task InvokeAsync(HttpContext context, IAuditLogger auditLogger)
    {
        Stopwatch time = Stopwatch.StartNew();
        string method = context.Request.Method;
        await next(context);
        time.Stop();
        string address = Faults.Address(context);

        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method) && !context.Items.ContainsKey(OnlyRead))
        {
            try
            {
                await auditLogger.LogAsync(new AuditEntry
                {
                    AuditId = Guid.NewGuid(),
                    EntityType = "HttpRequest",
                    EntityId = Cut($"{method}:{address}", 128),
                    Action = Cut($"{method} {address}", 64),
                    ActorId = "unverified",
                    ActorType = "UnverifiedHttp",
                    IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = null,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception fault)
            {
                // The answer is already on its way, so nobody else would tell.
                Faults.Note(context, logger, fault);
            }
        }

        logger.LogInformation("{Method} {Address} responded {StatusCode} in {ElapsedMs}ms", method, address, context.Response.StatusCode, time.ElapsedMilliseconds);
    }

    // The columns have this length. A longer value would not be stored at all.
    private static string Cut(string value, int length) => value.Length <= length ? value : value[..length];
}
