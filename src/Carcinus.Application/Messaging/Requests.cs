namespace Carcinus.Application.Messaging;

/// <summary>One thing that a caller wants. Exactly one handler answers it. Declare it as <see cref="ICommand{TResponse}"/> or <see cref="IQuery{TResponse}"/>.</summary>
public interface IRequest<TResponse>;

/// <summary>Changes something. It is written to the audit trail. Its handler saves once, at the end, so the change is stored as a whole or not at all.</summary>
public interface ICommand<TResponse> : IRequest<TResponse>;

/// <summary>Only reads.</summary>
public interface IQuery<TResponse> : IRequest<TResponse>;

/// <summary>Answers one kind of request. Every handler of this assembly is found by itself.</summary>
public interface IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken ct);
}

/// <summary>The rest of the way to the handler.</summary>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>(CancellationToken ct);

/// <summary>Surrounds every request, whatever its kind. The one registered first is the outermost.</summary>
public interface IPipelineBehavior<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct);
}

/// <summary>Takes a request through every behavior to its handler.</summary>
public interface ISender
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default);
}
