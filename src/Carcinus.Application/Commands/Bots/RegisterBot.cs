using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Commands.Bots;

public sealed record RegisterBotCommand : IRequest<BotRegistrationResponse>
{
    public string BotName { get; init; } = string.Empty;
    public string? ContactEmail { get; init; }
}

public sealed class RegisterBotCommandHandler
    : IRequestHandler<RegisterBotCommand, BotRegistrationResponse>
{
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;
    private readonly IMediator _mediator;

    public RegisterBotCommandHandler(IBotRepository botRepo, ITokenService tokenService, IMediator mediator)
    {
        _botRepo = botRepo;
        _tokenService = tokenService;
        _mediator = mediator;
    }

    public async Task<BotRegistrationResponse> Handle(
        RegisterBotCommand command, CancellationToken ct)
    {
        var exists = await _botRepo.ExistsAsync(command.BotName, ct);
        if (exists)
            throw new InvalidOperationException(ErrorCodes.BotAlreadyExists);

        var rawToken = _tokenService.GenerateToken();
        var (hash, salt) = _tokenService.HashToken(rawToken);

        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = command.BotName,
            WriteTokenHash = hash,
            WriteTokenSalt = salt,
            ContactEmail = command.ContactEmail,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };

        await _botRepo.AddAsync(bot, ct);

        try
        {
            await _mediator.Publish(new BotRegisteredEvent(bot.BotId, bot.BotName, bot.ContactEmail), ct);
        }
        catch
        {
        }

        return new BotRegistrationResponse(
            bot.BotId,
            bot.BotName,
            rawToken,
            bot.ContactEmail,
            bot.CreatedUtc,
            bot.UpdatedUtc
        );
    }
}
