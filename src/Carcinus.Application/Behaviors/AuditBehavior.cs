using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Behaviors;

public sealed class AuditBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IAuditLogger _auditLogger;

    public AuditBehavior(IAuditLogger auditLogger)
    {
        _auditLogger = auditLogger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next();

        var requestName = typeof(TRequest).Name;
        var action = requestName
            .Replace("Command", "")
            .Replace("Query", "");

        await _auditLogger.LogAsync(new AuditEntry
        {
            AuditId = Guid.NewGuid(),
            EntityType = requestName,
            EntityId = request.GetHashCode().ToString(),
            Action = action,
            ActorId = "system",
            ActorType = "Pipeline",
            Timestamp = DateTime.UtcNow
        }, cancellationToken);

        return response;
    }
}
