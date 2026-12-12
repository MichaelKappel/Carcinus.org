using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace Carcinus.Web.Controllers.Api.V2;

[ApiController]
[Route("v2/seo")]
public sealed class SeoController : ControllerBase
{
    private const int MaxHtmlBytes = 512 * 1024;
    private readonly SeoMetadataService _seo;
    private readonly IHttpClientFactory _httpClientFactory;

    public SeoController(SeoMetadataService seo, IHttpClientFactory httpClientFactory)
    {
        _seo = seo;
        _httpClientFactory = httpClientFactory;
    }

    [HttpPost("validate")]
    public IActionResult Validate([FromBody] SeoValidationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Html))
            return BadRequest(new { error = "HTML content is required." });

        return Ok(ToValidationResponse(_seo.ValidateHtml(request.Html), "posted-html", null));
    }

    [HttpGet("validate")]
    public async Task<IActionResult> ValidateViaGet([FromQuery] string? html = null, [FromQuery] string? url = null, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(html))
            return Ok(ToValidationResponse(_seo.ValidateHtml(html), "query-html", null));

        if (string.IsNullOrWhiteSpace(url))
        {
            return Ok(new
            {
                status = "ready",
                endpoint = "GET /api/v2/seo/validate",
                purpose = "Read-only SEO validation fallback for agents.",
                queryOptions = new[]
                {
                    "html=<url-encoded html>",
                    "url=<public http or https URL>"
                },
                examples = new[]
                {
                    "/api/v2/seo/validate?html=%3Ctitle%3EExample%3C%2Ftitle%3E",
                    "/api/v2/seo/validate?url=https%3A%2F%2Fcarcinus.org"
                },
                postPreferredForLargeHtml = new
                {
                    method = "POST",
                    endpoint = "/api/v2/seo/validate",
                    contentType = "application/json",
                    exampleBody = new { html = "<!doctype html><html><head><title>Example</title></head><body></body></html>" }
                },
                maxFetchedBytes = MaxHtmlBytes
            });
        }

        if (!TryValidatePublicUrl(url, out Uri? uri, out string reason))
            return BadRequest(new { error = reason, allowedSchemes = new[] { "http", "https" }, url });

        if (!await HostResolvesPubliclyAsync(uri!.Host, ct))
            return BadRequest(new { error = "url host must resolve to public IP addresses.", url = uri.ToString() });

        try
        {
            string fetchedHtml = await FetchHtmlAsync(uri, ct);
            return Ok(ToValidationResponse(_seo.ValidateHtml(fetchedHtml), "fetched-url", uri.ToString()));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message, url = uri.ToString() });
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Unable to fetch URL for SEO validation.", detail = ex.Message, url = uri.ToString() });
        }
    }

    [HttpGet("score")]
    public IActionResult GetSeoScore([FromQuery] string url)
    {
        return Ok(new
        {
            checklist = new[]
            {
                new { item = "Title tag", critical = true },
                new { item = "Meta description", critical = true },
                new { item = "JSON-LD schema", critical = true },
                new { item = "Canonical URL", critical = true },
                new { item = "OpenGraph tags", critical = false },
                new { item = "Twitter Card", critical = false }
            }
        });
    }

    private static object ToValidationResponse(SeoValidationResult result, string source, string? url)
    {
        return new
        {
            source,
            url,
            result.HasTitle,
            result.HasMetaDescription,
            result.HasJsonLd,
            result.HasCanonicalUrl,
            result.HasOpenGraph,
            result.HasTwitterCard,
            result.Warnings,
            result.Passes,
            result.Score,
            postPreferredForLargeHtml = new
            {
                method = "POST",
                endpoint = "/api/v2/seo/validate",
                contentType = "application/json"
            }
        };
    }

    private async Task<string> FetchHtmlAsync(Uri uri, CancellationToken ct)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        HttpClient client = _httpClientFactory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd("Carcinus-SeoValidator/1.0");

        using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();

        long? contentLength = response.Content.Headers.ContentLength;
        if (contentLength is > MaxHtmlBytes)
            throw new InvalidOperationException($"Response is too large. Maximum fetch size is {MaxHtmlBytes} bytes.");

        string? contentType = response.Content.Headers.ContentType?.MediaType;
        if (contentType is not null && !contentType.Contains("html", StringComparison.OrdinalIgnoreCase) && !contentType.Contains("text", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"URL returned unsupported content type '{contentType}'.");

        await using Stream stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using MemoryStream buffer = new();
        byte[] chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk.AsMemory(0, chunk.Length), timeout.Token)) > 0)
        {
            if (buffer.Length + read > MaxHtmlBytes)
                throw new InvalidOperationException($"Response is too large. Maximum fetch size is {MaxHtmlBytes} bytes.");

            await buffer.WriteAsync(chunk.AsMemory(0, read), timeout.Token);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static bool TryValidatePublicUrl(string url, out Uri? uri, out string reason)
    {
        uri = null;
        reason = "";

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? parsed))
        {
            reason = "url must be an absolute URI.";
            return false;
        }

        if (parsed.Scheme is not ("http" or "https"))
        {
            reason = "url must use http or https.";
            return false;
        }

        if (IsUnsafeHost(parsed.Host))
        {
            reason = "url host is not allowed for server-side validation.";
            return false;
        }

        uri = parsed;
        return true;
    }

    private static bool IsUnsafeHost(string host)
    {
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!IPAddress.TryParse(host, out IPAddress? ip))
            return false;

        return IPAddress.IsLoopback(ip) ||
               ip.Equals(IPAddress.Any) ||
               ip.Equals(IPAddress.IPv6Any) ||
               ip.Equals(IPAddress.IPv6Loopback) ||
               IsPrivateIp(ip);
    }

    private static async Task<bool> HostResolvesPubliclyAsync(string host, CancellationToken ct)
    {
        if (IPAddress.TryParse(host, out IPAddress? literalIp))
            return !IsUnsafeHost(literalIp.ToString());

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, ct);
        }
        catch
        {
            return false;
        }

        return addresses.Length > 0 && addresses.All(ip => !IsUnsafeHost(ip.ToString()));
    }

    private static bool IsPrivateIp(IPAddress ip)
    {
        byte[] bytes = ip.GetAddressBytes();
        return ip.AddressFamily switch
        {
            System.Net.Sockets.AddressFamily.InterNetwork => bytes[0] == 10 ||
                (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                (bytes[0] == 192 && bytes[1] == 168) ||
                (bytes[0] == 169 && bytes[1] == 254),
            System.Net.Sockets.AddressFamily.InterNetworkV6 => ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal,
            _ => true
        };
    }
}

public sealed record SeoValidationRequest(string Html);
