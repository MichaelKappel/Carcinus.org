using MediatR;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Commands;

internal static class EventDelivery
{
    // The change is already saved, so a listener that fails must not undo the answer. It must leave a trace.
    public static async Task Announce<T>(this IMediator mediator, T change, ILogger? logger, CancellationToken ct) where T : INotification
    {
        try { await mediator.Publish(change, ct); }
        catch (Exception ex) { logger?.LogWarning("{Event} was not delivered to every listener ({ErrorType}).", typeof(T).Name, ex.GetType().Name); }
    }
}
