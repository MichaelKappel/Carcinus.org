using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Bots;

public sealed record CheckBotAvailabilityQuery : IRequest<AvailabilityResult>
{
    public string BotName { get; init; } = string.Empty;
}

public sealed record AvailabilityResult(bool Available);

public sealed class CheckBotAvailabilityQueryHandler
    : IRequestHandler<CheckBotAvailabilityQuery, AvailabilityResult>
{
    private readonly IBotRepository _botRepo;

    public CheckBotAvailabilityQueryHandler(IBotRepository botRepo) => _botRepo = botRepo;

    public async Task<AvailabilityResult> Handle(CheckBotAvailabilityQuery query, CancellationToken ct)
    {
        var exists = await _botRepo.ExistsAsync(query.BotName, ct);
        return new AvailabilityResult(!exists);
    }
}
