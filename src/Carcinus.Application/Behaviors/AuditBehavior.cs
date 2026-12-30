using Carcinus.Application.Messaging;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Behaviors;

/// <summary>Adds each change to the audit trail. Reads change nothing, and recording them only buried the changes.</summary>
public sealed class AuditBehavior<TRequest, TResponse>(IAuditLogger audit, ILogger<AuditBehavior<TRequest, TResponse>>? logger = null) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        TResponse response = await next(ct);
        if (request is not ICommand<TResponse>) return response;
        string name = typeof(TRequest).Name;
        Guid id = Guid.NewGuid();
        try
        {
            await audit.LogAsync(new AuditEntry
            {
                AuditId = id, EntityType = name, EntityId = id.ToString("N"), Action = name.Replace("Command", "", StringComparison.Ordinal),
                ActorId = "system", ActorType = "Pipeline", Timestamp = DateTime.UtcNow
            }, ct);
        }
        catch (Exception e)
        {
            // The change is saved and may have issued a credential. Reporting a failure now would lose it or invite a repeat.
            logger?.LogError("{Request} is missing in the audit trail ({ErrorType}).", name, e.GetBaseException().GetType().Name);
        }
        return response;
    }
}
