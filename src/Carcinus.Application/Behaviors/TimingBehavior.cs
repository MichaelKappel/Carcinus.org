using System.Diagnostics;
using Carcinus.Application.Messaging;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Behaviors;

/// <summary>Writes down each request with its time. Only an unusually slow one is worth a warning.</summary>
public sealed class TimingBehavior<TRequest, TResponse>(ILogger<TimingBehavior<TRequest, TResponse>> logger, TimeProvider? clock = null) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    // Checking a key takes a good part of a second on purpose, and the first request after a start takes longer.
    public static readonly TimeSpan Slow = TimeSpan.FromSeconds(3);

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        TimeProvider time = clock ?? TimeProvider.System;
        long start = time.GetTimestamp();
        TResponse response = await next(ct);
        TimeSpan taken = time.GetElapsedTime(start);
        logger.Log(taken > Slow ? LogLevel.Warning : LogLevel.Information, "{Request} took {Milliseconds} ms", typeof(TRequest).Name, (long)taken.TotalMilliseconds);
        return response;
    }
}
