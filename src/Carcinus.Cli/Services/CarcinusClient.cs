using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carcinus.Cli.Services;

public sealed class CarcinusClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public CarcinusClient(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? origin) ||
            (origin.Scheme != "https" && !(origin.Scheme == "http" && origin.IsLoopback)) ||
            origin.AbsolutePath != "/" || !string.IsNullOrEmpty(origin.UserInfo) || !string.IsNullOrEmpty(origin.Query) || !string.IsNullOrEmpty(origin.Fragment))
            throw new ArgumentException("Configure the trusted HTTPS Web origin without /api or other path; HTTP is permitted only on loopback.");
        _baseUrl = origin.GetLeftPart(UriPartial.Authority);
        _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(_baseUrl) };
        _http.DefaultRequestHeaders.Add("User-Agent", "carcinus-cli/1.0");
    }

    public void Dispose() => _http.Dispose();

    private async Task<T> PostAsync<T>(string path, object payload, string? token = null, HttpMethod? method = null, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new HttpRequestMessage(method ?? HttpMethod.Post, $"{_baseUrl}{path}")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload, JsonOpts), Encoding.UTF8, "application/json")
        };
        if (token is not null)
            request.Headers.Add("X-Site-Token", token);

        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);
        EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOpts, cancellationToken))!;
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken = default)
    {
        using HttpResponseMessage response = await _http.GetAsync(path, cancellationToken);
        EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOpts, cancellationToken))!;
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode) throw new CarcinusApiException((int)response.StatusCode, "Request failed; inspect authorized readback before retrying.");
    }

    // Bot endpoints
    public async Task<BotRegResponse> RegisterBotAsync(string botName, string? email = null, CancellationToken cancellationToken = default) =>
        await PostAsync<BotRegResponse>("/api/v2/bots", new { botName, contactEmail = email }, cancellationToken: cancellationToken);

    public async Task<BotInfoResponse> GetBotAsync(string botName, CancellationToken cancellationToken = default) =>
        await GetAsync<BotInfoResponse>($"/api/v2/bots/{Uri.EscapeDataString(botName)}", cancellationToken: cancellationToken);

    public async Task<AvailabilityResponse> CheckAvailabilityAsync(string botName, CancellationToken cancellationToken = default) =>
        await GetAsync<AvailabilityResponse>($"/api/v2/bots/availability/{Uri.EscapeDataString(botName)}", cancellationToken: cancellationToken);

    public async Task RequestTokenResetAsync(string botName, string email, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"/api/v2/bots/{Uri.EscapeDataString(botName)}/reset-token/request", new { email }, cancellationToken: cancellationToken);

    public async Task<TokenResetResponse> ResetTokenAsync(string botName, string challenge, CancellationToken cancellationToken = default) =>
        await PostAsync<TokenResetResponse>($"/api/v2/bots/{Uri.EscapeDataString(botName)}/reset-token", new { challenge }, cancellationToken: cancellationToken);

    // Site endpoints
    public async Task<SiteResponse> CreateSiteAsync(string botName, string title, string htmlTemplate, string writeToken, string? description = null, string? markdown = null, CancellationToken cancellationToken = default) =>
        await PostAsync<SiteResponse>("/api/v2/sites", new
        {
            botName, title, description, htmlTemplate, markdownContent = markdown, writeToken
        }, cancellationToken: cancellationToken);

    public async Task<SiteResponse> UpdateSiteAsync(Guid siteId, string botName, string writeToken, string? title = null, string? desc = null, string? html = null, string? md = null, bool? isPublished = null, CancellationToken cancellationToken = default) =>
        await PostAsync<SiteResponse>($"/api/v2/sites/{siteId}", new
        {
            botName, writeToken, title, description = desc, htmlTemplate = html, markdownContent = md, isPublished
        }, method: HttpMethod.Put, cancellationToken: cancellationToken);

    public async Task<PublishResponse> PublishSiteAsync(Guid siteId, string botName, string writeToken, CancellationToken cancellationToken = default) =>
        await PostAsync<PublishResponse>($"/api/v2/sites/{siteId}/publish", new { botName, writeToken }, cancellationToken: cancellationToken);

    public async Task DeleteSiteAsync(Guid siteId, string botName, string writeToken, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Delete, $"{_baseUrl}/api/v2/sites/{siteId}")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { botName, writeToken }, JsonOpts),
                Encoding.UTF8, "application/json")
        };
        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);
        EnsureSuccess(response);
    }

    public async Task<SiteResponse> GetOwnedSiteAsync(string botName, string token, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/sites/by-bot/{Uri.EscapeDataString(botName)}");
        request.Headers.Add("X-Site-Token", token);
        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);
        EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<SiteResponse>(JsonOpts, cancellationToken))!;
    }

    public async Task<List<SiteResponse>> ListOwnedSitesAsync(string botName, string token, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, "/api/v2/sites");
        request.Headers.Add("X-Bot-Name", botName);
        request.Headers.Add("X-Site-Token", token);
        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);
        EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<List<SiteResponse>>(JsonOpts, cancellationToken))!;
    }

    public Task<PublicSiteEnvelope> ListPublicSitesAsync(int offset = 0, CancellationToken cancellationToken = default) =>
        GetAsync<PublicSiteEnvelope>($"/api/v2/public/sites?offset={offset}&limit=50", cancellationToken: cancellationToken);

    // Webhook endpoints
    public async Task<List<WebhookResponse>> ListWebhooksAsync(string botName, string token, int offset = 0, int limit = 20, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/bots/{Uri.EscapeDataString(botName)}/webhooks?offset={offset}&limit={limit}");
        request.Headers.Add("X-Site-Token", token);
        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken); EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<List<WebhookResponse>>(JsonOpts, cancellationToken))!;
    }

    public async Task DeleteWebhookAsync(Guid webhookId, string botName, string writeToken, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Delete, $"{_baseUrl}/api/v2/bots/{Uri.EscapeDataString(botName)}/webhooks/{webhookId}");
        request.Headers.Add("X-Site-Token", writeToken);
        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);
        EnsureSuccess(response);
    }

    // Health
    public async Task<HealthResponse> HealthAsync(CancellationToken cancellationToken = default) =>
        await GetAsync<HealthResponse>("/health", cancellationToken: cancellationToken);
}

// Response types
public sealed record BotRegResponse(Guid BotId, string BotName, string WriteToken, string? ContactEmail);
public sealed record BotInfoResponse(Guid BotId, string BotName, DateTime CreatedUtc);
public sealed record AvailabilityResponse(bool Available);
public sealed record TokenResetResponse(bool Success, string WriteToken);
public sealed record SiteResponse(Guid SiteId, string Title, string? Description, bool IsPublished, int Version, DateTime UpdatedUtc);
public sealed record PublicSiteInfo(string Slug, string Title, string? Description, string PublicUrl, DateTime UpdatedUtc);
public sealed record PublicSitePage(List<PublicSiteInfo> Items, int? NextOffset, bool LimitReached);
public sealed record PublicSiteEnvelope(string Code, PublicSitePage? Data);
public sealed record PublishResponse(bool Published, string PublicUrl);
public sealed record WebhookResponse(Guid WebhookId, string[] Events, bool IsActive, string? DeliveryStatus);
public sealed record HealthResponse(string Status, Dictionary<string, string> Checks);

public sealed class CarcinusApiException : Exception
{
    public int StatusCode { get; }
    public CarcinusApiException(int statusCode, string body) : base($"API error ({statusCode}): {body}")
        => StatusCode = statusCode;
}
