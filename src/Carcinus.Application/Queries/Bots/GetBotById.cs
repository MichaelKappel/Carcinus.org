using Carcinus.Application.DTOs;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Bots;

public sealed record GetBotByIdQuery : IRequest<BotDto>
{
    public Guid BotId { get; init; }
}

public sealed class GetBotByIdQueryHandler
    : IRequestHandler<GetBotByIdQuery, BotDto>
{
    private readonly IBotRepository _botRepo;

    public GetBotByIdQueryHandler(IBotRepository botRepo) => _botRepo = botRepo;

    public async Task<BotDto> Handle(GetBotByIdQuery query, CancellationToken ct)
    {
        var bot = await _botRepo.GetByIdAsync(query.BotId, ct);
        if (bot is null)
            throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        return new BotDto(bot.BotId, bot.BotName, bot.ContactEmail, bot.CreatedUtc, bot.UpdatedUtc);
    }
}
