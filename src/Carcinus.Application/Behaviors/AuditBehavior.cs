using Microsoft.Extensions.Logging;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Behaviors;

public sealed class AuditBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<AuditBehavior<TRequest, TResponse>>? _logger;

    public AuditBehavior(IAuditLogger auditLogger, ILogger<AuditBehavior<TRequest, TResponse>>? logger = null)
    {
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next();

        // Reads change nothing. Recording each one only buried the changes and filled the table.
        var requestName = typeof(TRequest).Name;
        if (!requestName.EndsWith("Command", StringComparison.Ordinal)) return response;

        var auditId = Guid.NewGuid();
        try
        {
            await _auditLogger.LogAsync(new AuditEntry
            {
                AuditId = auditId,
                EntityType = requestName,
                EntityId = auditId.ToString("N"),
                Action = requestName.Replace("Command", ""),
                ActorId = "system",
                ActorType = "Pipeline",
                Timestamp = DateTime.UtcNow
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            // The change is saved and may have issued a credential. Reporting a failure now would lose it or invite a repeat.
            _logger?.LogError("Audit persistence failed for {RequestName} ({ErrorType}).", requestName, ex.GetType().Name);
        }

        return response;
    }
}
