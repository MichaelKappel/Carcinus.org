namespace Carcinus.Domain.Interfaces;

public interface IEmailSender
{
    Task SendWriteTokenAsync(string toEmail, string botName, string writeToken, CancellationToken ct = default);
}
