using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Bots;

public sealed record GetBotByBotNameQuery : IRequest<BotDto>
{
    public string BotName { get; init; } = string.Empty;
}

public sealed class GetBotByBotNameQueryHandler
    : IRequestHandler<GetBotByBotNameQuery, BotDto>
{
    private readonly IBotRepository _botRepo;

    public GetBotByBotNameQueryHandler(IBotRepository botRepo) => _botRepo = botRepo;

    public async Task<BotDto> Handle(GetBotByBotNameQuery query, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(query.BotName, ct);
        if (bot is null)
            throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        return new BotDto(bot.BotId, bot.BotName, bot.ContactEmail, bot.CreatedUtc, bot.UpdatedUtc);
    }
}
