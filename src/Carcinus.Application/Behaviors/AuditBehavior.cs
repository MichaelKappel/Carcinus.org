using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Queries.Content;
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

        var requestName = typeof(TRequest).Name;
        var action = requestName
            .Replace("Command", "")
            .Replace("Query", "");

        var auditId = Guid.NewGuid();
        try
        {
        await _auditLogger.LogAsync(new AuditEntry
        {
            AuditId = auditId,
            EntityType = requestName,
            EntityId = auditId.ToString("N"),
            Action = action,
            ActorId = "system",
            ActorType = "Pipeline",
            Timestamp = DateTime.UtcNow
        }, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
            (request is RegisterBotCommand or ResetBotTokenCommand or RequestBotTokenResetCommand or GetLlmstxtQuery or GetLlmstxtFullQuery or GetSitesMarkdownQuery))
        {
            // These operations already returned a credential or a safe read result. Do not lose it due to a later audit failure.
            _logger?.LogWarning("Audit persistence failed for {RequestName} ({ErrorType}).", requestName, ex.GetType().Name);
        }

        return response;
    }
}
