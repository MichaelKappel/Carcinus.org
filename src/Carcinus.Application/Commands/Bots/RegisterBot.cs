using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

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
    private readonly ILogger<RegisterBotCommandHandler>? _logger;

    public RegisterBotCommandHandler(IBotRepository botRepo, ITokenService tokenService, IMediator mediator, ILogger<RegisterBotCommandHandler>? logger = null)
    {
        _botRepo = botRepo;
        _tokenService = tokenService;
        _mediator = mediator;
        _logger = logger;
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

        await _mediator.Announce(new BotRegisteredEvent(bot.BotId, bot.BotName, bot.ContactEmail), _logger, ct);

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
