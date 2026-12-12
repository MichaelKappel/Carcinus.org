using System.Net.Http.Headers;
using System.Text;
using Carcinus.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Services;

internal sealed class MailgunEmailSender : IEmailSender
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
}
