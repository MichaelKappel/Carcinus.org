using Carcinus.Domain.Interfaces;
using Hangfire;

namespace Carcinus.Infrastructure.Services;

internal sealed class BackgroundEmailSender : IEmailSender
{
    private readonly IBackgroundJobClient _backgroundJobs;

    public BackgroundEmailSender(IBackgroundJobClient backgroundJobs)
    {
        _backgroundJobs = backgroundJobs;
    }

    public Task SendWriteTokenAsync(string toEmail, string botName, string writeToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(toEmail)) return Task.CompletedTask;

        _backgroundJobs.Enqueue<MailgunEmailSender>(
            sender => sender.SendWriteTokenAsync(toEmail, botName, writeToken, CancellationToken.None));

        return Task.CompletedTask;
    }
}
