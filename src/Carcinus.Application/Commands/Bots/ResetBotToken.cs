using Carcinus.Domain;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;
using Carcinus.Domain.Entities;

namespace Carcinus.Application.Commands.Bots;

public sealed record ResetBotTokenCommand : ICommand<string>
{
    public string BotName { get; init; } = string.Empty;
    public string Challenge { get; init; } = string.Empty;
}

public sealed class ResetBotTokenCommandHandler(
    IBotRepository bots, ITokenService tokens, BotResetProofService proofs)
    : IRequestHandler<ResetBotTokenCommand, string>
{
    public async Task<string> Handle(ResetBotTokenCommand command, CancellationToken ct)
    {
        Bot? bot = await bots.GetByBotNameAsync(command.BotName, ct);
        if (bot is null || !proofs.Verify(bot, command.Challenge))
            throw new UnauthorizedException("Invalid or expired recovery challenge.");

        string rawToken = tokens.GenerateToken();
        (string hash, string salt) = tokens.HashToken(rawToken);
        // Compare and replace in one database statement: two redemptions cannot both succeed.
        if (!await bots.TryRotateTokenAsync(bot, hash, salt, DateTime.UtcNow, ct))
            throw new UnauthorizedException("Invalid or expired recovery challenge.");
        return rawToken;
    }
}
