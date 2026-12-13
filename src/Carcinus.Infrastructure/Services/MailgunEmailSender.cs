using System.Net.Http.Headers;
using System.Text;
using Carcinus.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Services;

internal sealed class MailgunEmailSender : IEmailSender, IBotResetEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MailgunEmailSender> _logger;

    public MailgunEmailSender(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<MailgunEmailSender> logger)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task SendWriteTokenAsync(string toEmail, string botName, string writeToken, CancellationToken ct = default)
    {
        var apiKey = _configuration["Mailgun:ApiKey"] ?? Environment.GetEnvironmentVariable("MAILGUN_API_KEY");
        var domain = _configuration["Mailgun:Domain"] ?? "carcinus.org";
        var baseUrl = (_configuration["Mailgun:BaseUrl"] ?? "https://api.mailgun.net").TrimEnd('/');
        var fromEmail = _configuration["Mailgun:FromEmail"] ?? $"noreply@{domain}";

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("Mailgun API key is missing; skipping token email to {Email} for {BotName}.", toEmail, botName);
            return;
        }

        var client = _httpClientFactory.CreateClient();
        var authBytes = Encoding.ASCII.GetBytes($"api:{apiKey}");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));

        var endpoint = $"{baseUrl}/v3/{domain}/messages";
        var body = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["from"] = $"Carcinus <{fromEmail}>",
            ["to"] = toEmail,
            ["subject"] = $"Your Carcinus API key for {botName}",
            ["text"] = $"Bot: {botName}\nNew API key (write token): {writeToken}\nHeader: X-Site-Token\n\nIf you did not request this, rotate again immediately."
        });

        using var response = await client.PostAsync(endpoint, body, ct);
        if (!response.IsSuccessStatusCode)
        {
            var payload = await response.Content.ReadAsStringAsync(ct);
            _logger.LogWarning("Mailgun send failed for {BotName} to {Email}. Status={StatusCode}, Body={Body}", botName, toEmail, (int)response.StatusCode, payload);
        }
    }
    public async Task SendResetChallengeAsync(string toEmail, string botName, string challenge, CancellationToken ct = default)
    {
        var apiKey = _configuration["Mailgun:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            apiKey = Environment.GetEnvironmentVariable("MAILGUN_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Recovery email is not configured.");
        var domain = _configuration["Mailgun:Domain"] ?? "carcinus.org";
        var baseUrl = (_configuration["Mailgun:BaseUrl"] ?? "https://api.mailgun.net").TrimEnd('/');
        var fromEmail = _configuration["Mailgun:FromEmail"] ?? $"noreply@{domain}";
        if (!Uri.TryCreate($"{baseUrl}/v3/{domain}/messages", UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo))
            throw new InvalidOperationException("Recovery email requires a configured HTTPS provider.");
        using var client = _httpClientFactory.CreateClient("Carcinus.BotRecovery");
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"api:{apiKey}")));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["from"] = $"Carcinus <{fromEmail}>",
            ["to"] = toEmail,
            ["subject"] = "Carcinus credential recovery challenge",
            ["text"] = $"Bot: {botName}\nRecovery challenge (expires in 10 minutes): {challenge}\nUse only in the recovery confirmation POST body. If you did not request recovery, ignore this message. Your current token has not been changed."
        });
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Recovery email delivery failed.");
    }
}
