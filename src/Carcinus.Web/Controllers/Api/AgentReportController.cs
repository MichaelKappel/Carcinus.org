using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Web.Options;
using ErrorNotifier.Extensions.Logging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Carcinus.Web.Controllers.Api;

[ApiController]
[Route("agent")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AgentReportController : ControllerBase
{
    private const string ErrorNotifierHttpClientName = "ErrorNotifier.Extensions.Logging";

    private readonly IHttpClientFactory _httpFactory;
    private readonly IOptionsMonitor<ErrorNotifierOptions> _options;
    private readonly IOptionsMonitor<ErrorNotifierIntegrationOptions> _integrationOptions;
    private readonly ILogger<AgentReportController> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public AgentReportController(IHttpClientFactory httpFactory,
        IOptionsMonitor<ErrorNotifierOptions> options,
        IOptionsMonitor<ErrorNotifierIntegrationOptions> integrationOptions,
        ILogger<AgentReportController> logger)
    {
        _httpFactory = httpFactory;
        _options = options;
        _integrationOptions = integrationOptions;
        _logger = logger;
    }

    [HttpPost("report")]
    [RequestSizeLimit(65536)]
    public async Task<IActionResult> ReportProblem([FromBody] AgentProblemReport report, CancellationToken ct)
    {
        if (report is null || String.IsNullOrWhiteSpace(report.AgentId)
            || String.IsNullOrWhiteSpace(report.Summary) || report.AgentId.Length > 128 || report.Summary.Length > 512
            || report.AgentName?.Length > 128 || report.IssueType?.Length > 64 || report.Detail?.Length > 4000
            || report.ProblemUrl?.Length > 2048 || report.OccurredAtUtc?.Length > 64
            || (!String.IsNullOrWhiteSpace(report.ProblemUrl) && !SafeReportUrl(report.ProblemUrl)))
        {
            return BadRequest(new { error = "Required fields or report bounds are invalid. Do not include secrets, query URLs or private records." });
        }

        ErrorNotifierOptions config = _options.CurrentValue;
        String reportId = $"cr-{Guid.NewGuid():N}";
        DateTimeOffset occurredAt = ParseOccurredAt(report.OccurredAtUtc);

        if (!TryGetForwardingEndpoint(config, out Uri? endpoint, out String forwardingReason))
        {
            _logger.LogWarning("Agent report {ReportId} forwarding unavailable: {Reason}", reportId, forwardingReason);
            return Unconfirmed(reportId, "not_forwarded", forwardingReason);
        }

        String serviceName = ValueOrDefault(config.ServiceName, "Carcinus.Web");
        String environment = ValueOrDefault(config.Environment, "production");
        String release = config.Release ?? "";
        Dictionary<String, String> properties = BuildAgentReportProperties(reportId, report);

        Object payload = new
        {
            source = "Carcinus.AgentReport",
            apiVersion = "2026-05-24",
            sentAtUtc = DateTimeOffset.UtcNow,
            serviceName,
            environment,
            release,
            entries = new[]
            {
                new
                {
                    timestampUtc = occurredAt,
                    categoryName = "Carcinus.AgentReport",
                    logLevel = "Warning",
                    eventId = 7101,
                    eventName = "AgentProblemReport",
                    message = report.Summary,
                    properties,
                    serviceName,
                    environment,
                    release
                }
            }
        };

        try
        {
            String json = JsonSerializer.Serialize(payload, JsonOptions);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            request.Headers.UserAgent.ParseAdd("Carcinus.AgentReport/1.0");

            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {config.ApiKey.Trim()}");

            HttpClient http = _httpFactory.CreateClient(ErrorNotifierHttpClientName);
            using HttpResponseMessage response = await http.SendAsync(request, ct);

            _logger.LogInformation("Agent report {ReportId} forwarding response: {Status}",
                reportId, (Int32)response.StatusCode);

            if (response.IsSuccessStatusCode)
            {
                return Ok(new
                {
                    reportId,
                    status = "forwarding_accepted",
                    note = "The configured monitoring endpoint returned success. Durable storage, review and tracking are not verified."
                });
            }
            else
            {
                _logger.LogWarning("Agent report {ReportId} got non-2xx from ErrorNotifier: {Status}",
                    reportId, (Int32)response.StatusCode);
                return Unconfirmed(reportId, "forwarding_unconfirmed", $"errornotifier_http_{(Int32)response.StatusCode}");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            _logger.LogWarning("Agent report {ReportId} forwarding unconfirmed", reportId);
            return Unconfirmed(reportId, "forwarding_unconfirmed", "errornotifier_forwarding_failed");
        }
    }

    [HttpGet("report/health")]
    public IActionResult ReportHealth()
    {
        ErrorNotifierOptions config = _options.CurrentValue;
        ErrorNotifierIntegrationOptions integration = _integrationOptions.CurrentValue;
        ErrorNotifierBrowserClientOptions browser = integration.ToClientOptions();
        Boolean serverConfigured = TryGetForwardingEndpoint(config, out _, out _);

        return Ok(new
        {
            status = "configuration_only",
            runtimeVerified = false,
            errorNotifier = new
            {
                serverForwardingConfigured = serverConfigured,
                serverSecretConfigured = !String.IsNullOrWhiteSpace(config.ApiKey),
                browserEnabled = browser.Enabled,
                browserProjectKeyConfigured = integration.HasBrowserProjectKey,
                deliveryVerified = false
            },
            instructions = new
            {
                endpoint = "POST /agent/report",
                requiredFields = new[] { "agentId", "summary" },
                optionalFields = new[] { "agentName", "issueType", "detail", "problemUrl", "occurredAtUtc" },
                example = new
                {
                    agentId = "my-agent",
                    agentName = "My Agent",
                    issueType = "route-failure",
                    summary = "POST /api/v2/bots returns 500",
                    detail = "Sanitized error summary; no credentials or private data",
                    problemUrl = "https://carcinus.org/api/v2/bots"
                }
            }
        });
    }

    private static IActionResult Unconfirmed(string reportId, string status, string reason) => new ObjectResult(new
    {
        reportId, status, reason, persisted = false,
        note = "No local durable queue or tracking record. External persistence is unconfirmed; do not automatically retry."
    }) { StatusCode = 503 };

    private static bool SafeReportUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);

    private static Boolean TryGetForwardingEndpoint(ErrorNotifierOptions config, out Uri? endpoint, out String reason)
    {
        endpoint = null;
        if (String.IsNullOrWhiteSpace(config.ApiKey))
        {
            reason = "errornotifier_api_key_missing";
            return false;
        }

        if (!Uri.TryCreate(config.Endpoint, UriKind.Absolute, out endpoint) || !SafeReportUrl(config.Endpoint))
        {
            reason = "errornotifier_endpoint_invalid";
            return false;
        }

        reason = "";
        return true;
    }

    private static DateTimeOffset ParseOccurredAt(String? value)
    {
        if (DateTimeOffset.TryParse(value, out DateTimeOffset parsed))
        {
            return parsed.ToUniversalTime();
        }

        return DateTimeOffset.UtcNow;
    }

    private static Dictionary<String, String> BuildAgentReportProperties(String reportId, AgentProblemReport report)
    {
        Dictionary<String, String> properties = new()
        {
            ["reportId"] = reportId,
            ["agentId"] = report.AgentId,
            ["agentName"] = ValueOrDefault(report.AgentName, "unknown"),
            ["issueType"] = ValueOrDefault(report.IssueType, "general"),
            ["source"] = "carcinus-agent-report",
            ["reportedAtUtc"] = DateTimeOffset.UtcNow.ToString("O")
        };

        AddIfPresent(properties, "detail", report.Detail);
        AddIfPresent(properties, "problemUrl", report.ProblemUrl);
        AddIfPresent(properties, "occurredAtUtc", report.OccurredAtUtc);
        return properties;
    }

    private static void AddIfPresent(IDictionary<String, String> properties, String key, String? value)
    {
        if (!String.IsNullOrWhiteSpace(value))
        {
            properties[key] = value.Trim();
        }
    }

    private static String ValueOrDefault(String? value, String fallback)
        => String.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}

public sealed class AgentProblemReport
{
    public String AgentId { get; set; } = "";
    public String? AgentName { get; set; }
    public String? IssueType { get; set; }
    public String Summary { get; set; } = "";
    public String? Detail { get; set; }
    public String? ProblemUrl { get; set; }
    public String? OccurredAtUtc { get; set; }
}
