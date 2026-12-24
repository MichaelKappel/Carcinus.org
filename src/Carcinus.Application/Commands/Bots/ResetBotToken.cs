using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Commands.Bots;

public sealed record ResetBotTokenCommand : IRequest<string>
{
    public string BotName { get; init; } = string.Empty;
    public string Challenge { get; init; } = string.Empty;
}

public sealed class ResetBotTokenCommandHandler(
    IBotRepository bots, ITokenService tokens, BotResetProofService proofs, IMediator mediator, ILogger<ResetBotTokenCommandHandler>? logger = null)
    : IRequestHandler<ResetBotTokenCommand, string>
{
    public async Task<string> Handle(ResetBotTokenCommand command, CancellationToken ct)
    {
        var bot = await bots.GetByBotNameAsync(command.BotName, ct);
        if (bot is null || !proofs.Verify(bot, command.Challenge))
            throw new UnauthorizedAccessException("Invalid or expired recovery challenge.");

        var rawToken = tokens.GenerateToken();
        var (hash, salt) = tokens.HashToken(rawToken);
        // Compare and replace in one database statement: two redemptions cannot both succeed.
        if (!await bots.TryRotateTokenAsync(bot, hash, salt, DateTime.UtcNow, ct))
            throw new UnauthorizedAccessException("Invalid or expired recovery challenge.");

        await mediator.Announce(new BotTokenResetEvent(bot.BotId, bot.BotName), logger, ct);
        return rawToken;
    }
}
