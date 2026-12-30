using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.Application.Messaging;

/// <summary>The whole mediator of this program: a few lines in place of a library that asks for a license key and that left requests without an answer out of every behavior.</summary>
internal sealed class Sender(IServiceProvider services) : ISender
{
    // The kind of a request is only known when it runs. Its way to the handler is worked out once.
    private static readonly ConcurrentDictionary<Type, object> Ways = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Way<TResponse> way = (Way<TResponse>)Ways.GetOrAdd(request.GetType(), static kind => Activator.CreateInstance(typeof(Way<,>).MakeGenericType(kind, typeof(TResponse)))!);
        return way.Go(request, services, ct);
    }

    private abstract class Way<TResponse>
    {
        public abstract Task<TResponse> Go(IRequest<TResponse> request, IServiceProvider services, CancellationToken ct);
    }

    private sealed class Way<TRequest, TResponse> : Way<TResponse> where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> Go(IRequest<TResponse> request, IServiceProvider services, CancellationToken ct)
        {
            TRequest asked = (TRequest)request;
            RequestHandlerDelegate<TResponse> next = token => services.GetRequiredService<IRequestHandler<TRequest, TResponse>>().Handle(asked, token);
            foreach (IPipelineBehavior<TRequest, TResponse> behavior in services.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
            {
                RequestHandlerDelegate<TResponse> inner = next;
                next = token => behavior.Handle(asked, inner, token);
            }
            return next(ct);
        }
    }
}
