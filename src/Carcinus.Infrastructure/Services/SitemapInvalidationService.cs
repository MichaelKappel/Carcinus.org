using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Services;

public sealed class SitemapInvalidationService : BackgroundService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SitemapInvalidationService> _logger;

    public SitemapInvalidationService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<SitemapInvalidationService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task InvalidateAsync(CancellationToken ct = default)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            var url = _configuration["Web:SitemapInvalidateUrl"]
                ?? "https://carcinus.org/internal/sitemap-cache/invalidate";
            var key = _configuration["Sitemap:InvalidateKey"];

            var request = new HttpRequestMessage(HttpMethod.Post, url);
            if (!string.IsNullOrWhiteSpace(key))
                request.Headers.Add("X-Sitemap-Invalidate-Key", key);

            using var response = await client.SendAsync(request, ct);
            _logger.LogInformation("Sitemap cache invalidation sent. Status: {Status}",
                (int)response.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Sitemap cache invalidation failed");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Sitemap cache invalidation failed");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SitemapInvalidationService started");
        await Task.CompletedTask;
    }
}
