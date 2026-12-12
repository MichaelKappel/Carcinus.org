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
    public async Task<IActionResult> ReportProblem([FromBody] AgentProblemReport report, CancellationToken ct)
    {
        if (report is null || String.IsNullOrWhiteSpace(report.AgentId)
            || String.IsNullOrWhiteSpace(report.Summary))
        {
            return BadRequest(new { error = "agentId and summary are required" });
        }

        ErrorNotifierOptions config = _options.CurrentValue;
        String reportId = $"cr-{Guid.NewGuid():N}";
        DateTimeOffset occurredAt = ParseOccurredAt(report.OccurredAtUtc);

        if (!TryGetForwardingEndpoint(config, out Uri? endpoint, out String forwardingReason))
        {
            _logger.LogWarning("Agent report {ReportId} from {AgentId} was queued: {Reason}",
                reportId, report.AgentId, forwardingReason);

            return Queued(reportId,
                "Your report was received but ErrorNotifier server forwarding is not configured yet. It will be reviewed locally.",
                forwardingReason);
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
            var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            request.Headers.UserAgent.ParseAdd("Carcinus.AgentReport/1.0");

            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {config.ApiKey.Trim()}");

            HttpClient http = _httpFactory.CreateClient(ErrorNotifierHttpClientName);
            using HttpResponseMessage response = await http.SendAsync(request, ct);

            _logger.LogInformation("Agent report {ReportId} from {AgentId} sent: {Status}",
                reportId, report.AgentId, (Int32)response.StatusCode);

            if (response.IsSuccessStatusCode)
            {
                return Ok(new
                {
                    reportId,
                    status = "received",
                    trackingUrl = $"https://errornotifier.com/reports/{reportId}",
                    note = "Your report has been logged. The Carcinus operator reviews all agent problem reports."
                });
            }
            else
            {
                _logger.LogWarning("Agent report {ReportId} got non-2xx from ErrorNotifier: {Status}",
                    reportId, (Int32)response.StatusCode);
                return Queued(reportId,
                    "Your report was received but could not be confirmed by the monitoring system. It will be reviewed locally.",
                    $"errornotifier_http_{(Int32)response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Agent report {ReportId} failed to send to ErrorNotifier", reportId);
            return Queued(reportId,
                "Your report was received but could not be forwarded to the monitoring system. It has been logged locally and will be reviewed.",
                "errornotifier_forwarding_failed");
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
            status = "available",
            endpoint = config.Endpoint,
            serviceName = config.ServiceName,
            errorNotifier = new
            {
                serverForwardingConfigured = serverConfigured,
                serverSecretConfigured = !String.IsNullOrWhiteSpace(config.ApiKey),
                browserEnabled = browser.Enabled,
                browserProjectKeyConfigured = integration.HasBrowserProjectKey,
                browserStoreEndpoint = browser.Endpoint,
                browserVerificationEndpoint = browser.VerificationEndpoint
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
                    detail = "Full error response included below",
                    problemUrl = "https://carcinus.org/api/v2/bots"
                }
            }
        });
    }

    private static IActionResult Queued(String reportId, String note, String forwardingStatus)
        => new OkObjectResult(new
        {
            reportId,
            status = "queued",
            trackingUrl = $"https://errornotifier.com/reports/{reportId}",
            forwardingStatus,
            note
        });

    private static Boolean TryGetForwardingEndpoint(ErrorNotifierOptions config, out Uri? endpoint, out String reason)
    {
        endpoint = null;
        if (String.IsNullOrWhiteSpace(config.ApiKey))
        {
            reason = "errornotifier_api_key_missing";
            return false;
        }

        if (!Uri.TryCreate(config.Endpoint, UriKind.Absolute, out endpoint))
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
