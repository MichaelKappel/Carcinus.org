using Carcinus.Application.Messaging;
using FluentValidation;
using FluentValidation.Results;

namespace Carcinus.Application.Behaviors;

/// <summary>Refuses a request whose fields break its rules, before anything else happens.</summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        ValidationContext<TRequest> context = new ValidationContext<TRequest>(request);
        ValidationFailure[] failures = validators.SelectMany(v => v.Validate(context).Errors).ToArray();
        if (failures.Length != 0) throw new ValidationException(failures);
        return await next(ct);
    }
}
