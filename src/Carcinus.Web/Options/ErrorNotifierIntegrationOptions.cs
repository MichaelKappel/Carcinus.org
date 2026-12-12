using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorNotifier.Extensions.Logging;

namespace Carcinus.Web.Options;

public sealed class ErrorNotifierIntegrationOptions
{
    public const string SectionName = ErrorNotifierOptions.SectionName;

    public static readonly JsonSerializerOptions ClientJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private const string DefaultSdkUrl = "https://errornotifier.com/wp-content/plugins/errornotifier-core/assets/js/errornotifier-sdk.js";
    private const string DefaultStoreEndpoint = "https://errornotifier.com/wp-json/errornotifier/v1/store";
    private const string DefaultFeedbackEndpoint = "https://errornotifier.com/wp-json/errornotifier/v1/feedback";
    private const string DefaultVerificationEndpoint = "https://errornotifier.com/wp-json/errornotifier/v1/sdk-verify";

    public string ServiceName { get; set; } = "Carcinus.Web";

    public string Environment { get; set; } = "production";

    public string Release { get; set; } = "";

    public bool BrowserEnabled { get; set; } = true;

    public string BrowserProjectKey { get; set; } = "";

    public string BrowserSdkUrl { get; set; } = DefaultSdkUrl;

    public string BrowserStoreEndpoint { get; set; } = DefaultStoreEndpoint;

    public string BrowserFeedbackEndpoint { get; set; } = DefaultFeedbackEndpoint;

    public string BrowserVerificationEndpoint { get; set; } = DefaultVerificationEndpoint;

    public bool BrowserReportBug { get; set; } = true;

    public bool BrowserShowReportBugButton { get; set; } = true;

    public bool BrowserBasicStats { get; set; } = true;

    public string BrowserPageStatsDetail { get; set; } = "path";

    public string NormalizedBrowserSdkUrl => ValueOrDefault(BrowserSdkUrl, DefaultSdkUrl);

    public ErrorNotifierBrowserClientOptions ToClientOptions()
    {
        string projectKey = Trim(BrowserProjectKey);
        string serviceName = ValueOrDefault(ServiceName, "Carcinus.Web");

        return new ErrorNotifierBrowserClientOptions
        {
            Enabled = BrowserEnabled && projectKey.Length > 0,
            ProjectKey = projectKey,
            Endpoint = ValueOrDefault(BrowserStoreEndpoint, DefaultStoreEndpoint),
            FeedbackEndpoint = ValueOrDefault(BrowserFeedbackEndpoint, DefaultFeedbackEndpoint),
            VerificationEndpoint = ValueOrDefault(BrowserVerificationEndpoint, DefaultVerificationEndpoint),
            Environment = ValueOrDefault(Environment, "production"),
            Release = Trim(Release),
            ReportBug = BrowserReportBug,
            ShowReportBugButton = BrowserShowReportBugButton,
            BasicStats = BrowserBasicStats,
            PageStatsDetail = NormalizePageStatsDetail(BrowserPageStatsDetail),
            Tags = new Dictionary<string, string>
            {
                ["service"] = serviceName,
                ["source"] = "carcinus-web"
            },
            Contexts = new Dictionary<string, string>
            {
                ["application"] = "Carcinus.org"
            }
        };
    }

    public bool HasBrowserProjectKey => Trim(BrowserProjectKey).Length > 0;

    private static string ValueOrDefault(string value, string fallback)
    {
        string trimmed = Trim(value);
        return trimmed.Length == 0 ? fallback : trimmed;
    }

    private static string Trim(string value) => (value ?? string.Empty).Trim();

    private static string NormalizePageStatsDetail(string value)
    {
        string normalized = ValueOrDefault(value, "path").ToLowerInvariant().Replace('-', '_');
        return normalized switch
        {
            "off" or "domain" or "path" or "path_query" or "url" => normalized,
            "none" or "false" => "off",
            "full" or "full_url" or "page_url" => "url",
            "query" or "path_with_query" or "path_querystring" => "path_query",
            _ => "path"
        };
    }
}

public sealed class ErrorNotifierBrowserClientOptions
{
    public bool Enabled { get; set; }

    public string ProjectKey { get; set; } = "";

    public string Endpoint { get; set; } = "";

    public string FeedbackEndpoint { get; set; } = "";

    public string VerificationEndpoint { get; set; } = "";

    public string Environment { get; set; } = "production";

    public string Release { get; set; } = "";

    public bool ReportBug { get; set; } = true;

    public bool ShowReportBugButton { get; set; } = true;

    public bool BasicStats { get; set; } = true;

    public string PageStatsDetail { get; set; } = "path";

    public IReadOnlyDictionary<string, string> Tags { get; set; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Contexts { get; set; } = new Dictionary<string, string>();
}
