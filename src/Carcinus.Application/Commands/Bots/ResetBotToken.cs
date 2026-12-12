using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Commands.Bots;

public sealed record ResetBotTokenCommand : IRequest<string>
{
    public string BotName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
}

public sealed class ResetBotTokenCommandHandler
    : IRequestHandler<ResetBotTokenCommand, string>
{
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;
    private readonly IEmailSender _emailSender;
    private readonly IMediator _mediator;

    public ResetBotTokenCommandHandler(
        IBotRepository botRepo,
        ITokenService tokenService,
        IEmailSender emailSender,
        IMediator mediator)
    {
        _botRepo = botRepo;
        _tokenService = tokenService;
        _emailSender = emailSender;
        _mediator = mediator;
    }

    public async Task<string> Handle(ResetBotTokenCommand command, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        if (string.IsNullOrWhiteSpace(command.Email))
            throw new ArgumentException("Email is required.", nameof(command.Email));

        if (bot.ContactEmail is null ||
            !string.Equals(bot.ContactEmail, command.Email, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Email does not match the bot's registered contact email.");

        var rawToken = _tokenService.GenerateToken();
        var (hash, salt) = _tokenService.HashToken(rawToken);

        bot.WriteTokenHash = hash;
        bot.WriteTokenSalt = salt;
        bot.UpdatedUtc = DateTime.UtcNow;
        await _botRepo.UpdateAsync(bot, ct);

        await _emailSender.SendWriteTokenAsync(command.Email, command.BotName, rawToken, ct);

        try { await _mediator.Publish(new BotTokenResetEvent(bot.BotId, bot.BotName), ct); } catch { }

        return rawToken;
    }
}
