using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carcinus.Cli.Services;

public sealed class CarcinusClient
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public CarcinusClient(string baseUrl, string? defaultToken = null)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _http = new HttpClient { BaseAddress = new Uri(_baseUrl) };
        _http.DefaultRequestHeaders.Add("User-Agent", "carcinus-cli/1.0");
        if (!string.IsNullOrWhiteSpace(defaultToken))
            _http.DefaultRequestHeaders.Add("X-Site-Token", defaultToken);
    }

    public void SetToken(string token) =>
        _http.DefaultRequestHeaders.Remove("X-Site-Token");

    private async Task<T> PostAsync<T>(string path, object payload, string? token = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}{path}")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload, JsonOpts), Encoding.UTF8, "application/json")
        };
        if (token is not null)
            request.Headers.Add("X-Site-Token", token);

        var response = await _http.SendAsync(request);
        await EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOpts))!;
    }

    private async Task<T> GetAsync<T>(string path)
    {
        var response = await _http.GetAsync(path);
        await EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOpts))!;
    }

    private async Task EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync();
        throw new CarcinusApiException((int)response.StatusCode, body);
    }

    // Bot endpoints
    public async Task<BotRegResponse> RegisterBotAsync(string botName, string? email = null) =>
        await PostAsync<BotRegResponse>("/api/v2/bots", new { botName, contactEmail = email });

    public async Task<BotInfoResponse> GetBotAsync(string botName) =>
        await GetAsync<BotInfoResponse>($"/api/v2/bots/{botName}");

    public async Task<AvailabilityResponse> CheckAvailabilityAsync(string botName) =>
        await GetAsync<AvailabilityResponse>($"/api/v2/bots/availability/{botName}");

    public async Task RequestTokenResetAsync(string botName, string email) =>
        await PostAsync<object>($"/api/v2/bots/{botName}/reset-token/request", new { email });

    public async Task<TokenResetResponse> ResetTokenAsync(string botName, string challenge) =>
        await PostAsync<TokenResetResponse>($"/api/v2/bots/{botName}/reset-token", new { challenge });

    // Site endpoints
    public async Task<SiteResponse> CreateSiteAsync(string botName, string title, string htmlTemplate, string writeToken, string? description = null, string? markdown = null) =>
        await PostAsync<SiteResponse>("/api/v2/sites", new
        {
            botName, title, description, htmlTemplate, markdownContent = markdown, writeToken
        });

    public async Task<SiteResponse> UpdateSiteAsync(Guid siteId, string botName, string writeToken, string? title = null, string? desc = null, string? html = null, string? md = null, bool? isPublished = null) =>
        await PostAsync<SiteResponse>($"/api/v2/sites/{siteId}", new
        {
            botName, writeToken, title, description = desc, htmlTemplate = html, markdownContent = md, isPublished
        });

    public async Task<PublishResponse> PublishSiteAsync(Guid siteId, string botName, string writeToken) =>
        await PostAsync<PublishResponse>($"/api/v2/sites/{siteId}/publish", new { botName, writeToken });

    public async Task DeleteSiteAsync(Guid siteId, string botName, string writeToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, $"{_baseUrl}/api/v2/sites/{siteId}")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { botName, writeToken }, JsonOpts),
                Encoding.UTF8, "application/json")
        };
        var response = await _http.SendAsync(request);
        await EnsureSuccess(response);
    }

    public async Task<List<SiteResponse>> ListSitesAsync(bool publishedOnly = true)
    {
        var path = publishedOnly ? "/api/v2/sites/published" : "/api/v2/sites";
        return await GetAsync<List<SiteResponse>>(path);
    }

    // Webhook endpoints
    public async Task<WebhookResponse> SubscribeWebhookAsync(string botName, string url, string? writeToken, string[]? events = null, string? secret = null) =>
        await PostAsync<WebhookResponse>($"/api/v2/bots/{botName}/webhooks", new { url, events, secret }, writeToken);

    public async Task<List<WebhookResponse>> ListWebhooksAsync(string botName) =>
        await GetAsync<List<WebhookResponse>>($"/api/v2/bots/{botName}/webhooks");

    public async Task DeleteWebhookAsync(Guid webhookId, string botName, string writeToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, $"{_baseUrl}/api/v2/bots/{botName}/webhooks/{webhookId}");
        request.Headers.Add("X-Site-Token", writeToken);
        var response = await _http.SendAsync(request);
        await EnsureSuccess(response);
    }

    public async Task TestWebhookAsync(Guid webhookId) =>
        await PostAsync<object>($"/api/v2/webhooks/{webhookId}/test", new { });

    // Health
    public async Task<HealthResponse> HealthAsync() =>
        await GetAsync<HealthResponse>("/health");
}

// Response types
public sealed record BotRegResponse(Guid BotId, string BotName, string WriteToken, string? ContactEmail);
public sealed record BotInfoResponse(Guid BotId, string BotName, DateTime CreatedUtc);
public sealed record AvailabilityResponse(bool Available);
public sealed record TokenResetResponse(bool Success, string WriteToken);
public sealed record SiteResponse(Guid SiteId, string Title, string? Description, bool IsPublished, int Version, DateTime UpdatedUtc);
public sealed record PublishResponse(bool Published, string OutputPath);
public sealed record WebhookResponse(Guid WebhookId, string Url, string[] Events, bool IsActive, string? Secret);
public sealed record HealthResponse(string Status, Dictionary<string, string> Checks);

public sealed class CarcinusApiException : Exception
{
    public int StatusCode { get; }
    public CarcinusApiException(int statusCode, string body) : base($"API error ({statusCode}): {body}")
        => StatusCode = statusCode;
}
