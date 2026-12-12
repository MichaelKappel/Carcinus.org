using Carcinus.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Behaviors;

public sealed class TransactionBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly SiteFactoryDbContext _db;

    public TransactionBehavior(SiteFactoryDbContext db)
    {
        _db = db;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var isCommand = typeof(TRequest).Name.EndsWith("Command");

        if (!isCommand)
            return await next();

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var response = await next();
            await transaction.CommitAsync(cancellationToken);
            return response;
        });
    }
}
