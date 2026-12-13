using System.Net.Mail;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Commands.Bots;

public sealed record RequestBotTokenResetCommand : IRequest<bool>
{
    public string BotName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
}

public sealed class RequestBotTokenResetCommandHandler(
    IBotRepository bots, BotResetProofService proofs, IBotResetEmailSender email,
    IRateLimiter limiter, ILogger<RequestBotTokenResetCommandHandler> logger)
    : IRequestHandler<RequestBotTokenResetCommand, bool>
{
    // Always acknowledge a well-formed request identically; do not reveal whether a mailbox matches.
    public async Task<bool> Handle(RequestBotTokenResetCommand command, CancellationToken ct)
    {
        var bot = await bots.GetByBotNameAsync(command.BotName, ct);
        if (bot?.ContactEmail is not { } address || !IsSingleAddress(address) ||
            !string.Equals(address, command.Email, StringComparison.OrdinalIgnoreCase))
            return true;
        if (!limiter.IsAllowed($"bot-reset:{bot.BotId:D}", 1, TimeSpan.FromMinutes(2)))
            return true;
        try
        {
            await email.SendResetChallengeAsync(address, bot.BotName, proofs.Issue(bot), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Provider errors may contain the proof or personal data. Never log their payload.
            logger.LogWarning("Bot recovery email delivery could not be confirmed.");
        }
        return true;
    }

    private static bool IsSingleAddress(string value) => value.Length <= 256 &&
        !value.Any(c => char.IsControl(c) || c == ',' || c == ';') &&
        MailAddress.TryCreate(value, out var parsed) && string.Equals(parsed.Address, value, StringComparison.Ordinal);
}
