namespace Carcinus.Domain.Interfaces;

/// <summary>Deliver a recovery proof directly to the registered mailbox, not a write token.</summary>
public interface IBotResetEmailSender
{
    Task SendResetChallengeAsync(string toEmail, string botName, string challenge, CancellationToken ct = default);
}
