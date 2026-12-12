using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Services;

internal sealed class HangfireWebhookDispatcher : IWebhookDispatcher
{
    private readonly IWebhookRepository _repo;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IBackgroundJobClient _backgroundJobs;
    private readonly ILogger<HangfireWebhookDispatcher> _logger;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public HangfireWebhookDispatcher(
        IWebhookRepository repo,
        IHttpClientFactory httpClientFactory,
        IBackgroundJobClient backgroundJobs,
        ILogger<HangfireWebhookDispatcher> logger)
    {
        _repo = repo;
        _httpClientFactory = httpClientFactory;
        _backgroundJobs = backgroundJobs;
        _logger = logger;
    }

    public async Task DispatchAsync(string eventType, string botName, object data, CancellationToken ct = default)
    {
        var subscriptions = await _repo.GetActiveByEventAsync(eventType, ct);

        foreach (var sub in subscriptions)
        {
            _backgroundJobs.Enqueue<HangfireWebhookDispatcher>(
                d => d.DeliverAsync(sub.WebhookId, eventType, botName, data, 0));
        }

        _logger.LogInformation("Enqueued {Count} webhook deliveries for {Event}", subscriptions.Count, eventType);
    }

    public async Task DeliverAsync(Guid webhookId, string eventType, string botName, object data, int retryNumber)
    {
        var sub = await _repo.GetByIdAsync(webhookId);
        if (sub is null || !sub.IsActive) return;

        var payload = JsonSerializer.Serialize(new
        {
            @event = eventType,
            botName,
            timestamp = DateTime.UtcNow.ToString("O"),
            data
        }, JsonOpts);

        var attempt = new WebhookDeliveryAttempt
        {
            AttemptId = Guid.NewGuid(),
            WebhookId = webhookId,
            EventType = eventType,
            Payload = payload,
            RetryNumber = retryNumber,
            TimestampUtc = DateTime.UtcNow
        };

        try
        {
            var client = _httpClientFactory.CreateClient("Webhooks");
            client.Timeout = TimeSpan.FromSeconds(10);

            var content = new StringContent(payload, Encoding.UTF8, "application/json");
            content.Headers.Add("X-Carcinus-Event", eventType);

            if (!string.IsNullOrWhiteSpace(sub.SecretHash))
            {
                var signature = ComputeHmac(payload, sub.SecretHash);
                content.Headers.Add("X-Carcinus-Signature", $"sha256={signature}");
            }

            using var response = await client.PostAsync(sub.Url, content);
            attempt.StatusCode = (int)response.StatusCode;
            attempt.ResponseBody = await TruncateResponse(response);
            attempt.Succeeded = response.IsSuccessStatusCode;

            sub.LastDeliveryUtc = DateTime.UtcNow;
            sub.FailedDeliveries = 0;
        }
        catch (HttpRequestException ex)
        {
            attempt.StatusCode = 0;
            attempt.ResponseBody = Truncate(ex.Message, 500);
            attempt.Succeeded = false;

            sub.FailedDeliveries++;
            _logger.LogWarning(ex, "Webhook delivery failed for {WebhookId} to {Url}", webhookId, sub.Url);
        }
        catch (TaskCanceledException ex)
        {
            attempt.StatusCode = 0;
            attempt.ResponseBody = Truncate(ex.Message, 500);
            attempt.Succeeded = false;

            sub.FailedDeliveries++;
            _logger.LogWarning(ex, "Webhook delivery cancelled for {WebhookId} to {Url}", webhookId, sub.Url);
        }

        await _repo.AddDeliveryAttemptAsync(attempt);

        if (!attempt.Succeeded && retryNumber < 3)
        {
            sub.IsActive = false;
            var delays = new[] { 1, 5, 30 };
            var delay = TimeSpan.FromSeconds(delays[Math.Min(retryNumber, 2)]);
            _backgroundJobs.Schedule<HangfireWebhookDispatcher>(
                d => d.DeliverAsync(webhookId, eventType, botName, data, retryNumber + 1),
                delay);
        }

        if (sub.FailedDeliveries >= 3)
            sub.IsActive = false;

        await _repo.UpdateAsync(sub);
    }

    private static string ComputeHmac(string payload, string secret)
    {
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        using var hmac = new HMACSHA256(key);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(hash);
    }

    private static async Task<string> TruncateResponse(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return Truncate(body, 1000);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
