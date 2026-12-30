using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;
using Carcinus.Domain.Entities;

namespace Carcinus.Application.Queries.Bots;

public sealed record GetBotByIdQuery : IQuery<BotDto>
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
        Bot? bot = await _botRepo.GetByIdAsync(query.BotId, ct);
        if (bot is null)
            throw new NotFoundException(ErrorCodes.BotNotFound);

        return new BotDto(bot.BotId, bot.BotName, bot.CreatedUtc, bot.UpdatedUtc);
    }
}
