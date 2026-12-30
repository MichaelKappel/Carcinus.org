using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;

namespace Carcinus.Application.Commands.Bots;

public sealed record RegisterBotCommand : ICommand<BotRegistrationResponse>
{
    public string BotName { get; init; } = string.Empty;
    public string? ContactEmail { get; init; }
}

public sealed class RegisterBotCommandHandler
    : IRequestHandler<RegisterBotCommand, BotRegistrationResponse>
{
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;

    public RegisterBotCommandHandler(IBotRepository botRepo, ITokenService tokenService)
    {
        _botRepo = botRepo;
        _tokenService = tokenService;
    }

    public async Task<BotRegistrationResponse> Handle(
        RegisterBotCommand command, CancellationToken ct)
    {
        bool exists = await _botRepo.ExistsAsync(command.BotName, ct);
        if (exists)
            throw new ConflictException(ErrorCodes.BotAlreadyExists);

        string rawToken = _tokenService.GenerateToken();
        (string hash, string salt) = _tokenService.HashToken(rawToken);

        Bot bot = new Bot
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
