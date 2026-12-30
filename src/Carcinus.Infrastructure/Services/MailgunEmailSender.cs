using System.Net.Http.Headers;
using System.Text;
using Carcinus.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Services;

internal sealed class MailgunEmailSender(IConfiguration configuration, IHttpClientFactory clients, ILogger<MailgunEmailSender> logger) : IBotResetEmailSender
{
    public async Task SendResetChallengeAsync(string toEmail, string botName, string challenge, CancellationToken ct = default)
    {
        string? apiKey = configuration["Mailgun:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey)) apiKey = Environment.GetEnvironmentVariable("MAILGUN_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey)) throw NotSent("no key is configured for the mail provider");
        string domain = configuration["Mailgun:Domain"] ?? "carcinus.org";
        string baseUrl = (configuration["Mailgun:BaseUrl"] ?? "https://api.mailgun.net").TrimEnd('/');
        string fromEmail = configuration["Mailgun:FromEmail"] ?? $"noreply@{domain}";
        if (!Uri.TryCreate($"{baseUrl}/v3/{domain}/messages", UriKind.Absolute, out Uri? endpoint) || endpoint.Scheme != Uri.UriSchemeHttps || endpoint.UserInfo.Length != 0)
            throw NotSent("the configured mail provider is no plain HTTPS address");
        using HttpClient client = clients.CreateClient("Carcinus.BotRecovery");
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"api:{apiKey}")));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["from"] = $"Carcinus <{fromEmail}>",
            ["to"] = toEmail,
            ["subject"] = "Carcinus credential recovery challenge",
            ["text"] = $"Bot: {botName}\nRecovery challenge (expires in 10 minutes): {challenge}\nUse only in the recovery confirmation POST body. If you did not request recovery, ignore this message. Your current token has not been changed."
        });
        using HttpResponseMessage response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw NotSent($"the mail provider answered {(int)response.StatusCode}");
    }

    // The caller only hears that mail may be on its way. Without this line nobody would know that it never is.
    private InvalidOperationException NotSent(string reason)
    {
        logger.LogError("Recovery mail was not sent: {Reason}.", reason);
        return new(reason);
    }
}
