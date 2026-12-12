using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Carcinus.Web;

public static class AgentStatusProblemResponses
{
    private static readonly IReadOnlyDictionary<string, string> DiscoveryLinks = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["openApi"] = "/.well-known/openapi.json",
        ["agentManifest"] = "/.well-known/ai-agent.json",
        ["llms"] = "/llms.txt",
        ["xmlSitemap"] = "/sitemap.xml",
        ["htmlSiteMap"] = "/site-map",
        ["health"] = "/api/health"
    };

    public static IReadOnlyDictionary<string, string> CreateDiscoveryLinks() => DiscoveryLinks;

    public static bool IsAgentReadableStatusRequest(HttpContext http)
    {
        string path = GetRequestPath(http);
        string accept = http.Request.Headers.Accept.ToString();
        string userAgent = http.Request.Headers.UserAgent.ToString();

        return path.StartsWith("/api", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/.well-known", StringComparison.OrdinalIgnoreCase) ||
               accept.Contains("json", StringComparison.OrdinalIgnoreCase) ||
               accept.Contains("text/plain", StringComparison.OrdinalIgnoreCase) ||
               accept.Contains("text/markdown", StringComparison.OrdinalIgnoreCase) ||
               userAgent.Contains("agent", StringComparison.OrdinalIgnoreCase) ||
               userAgent.Contains("bot", StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<bool> TryWriteAsync(HttpContext http)
    {
        if (http.Response.HasStarted || !IsAgentReadableStatusRequest(http))
            return false;

        return http.Response.StatusCode switch
        {
            StatusCodes.Status404NotFound => await WriteNotFoundAsync(http),
            StatusCodes.Status405MethodNotAllowed => await WriteMethodNotAllowedAsync(http),
            _ => false
        };
    }

    private static async Task<bool> WriteNotFoundAsync(HttpContext http)
    {
        string path = GetRequestPath(http);
        await WriteProblemJsonAsync(http, new
        {
            type = "https://carcinus.org/problems/not-found",
            title = "Not Found",
            status = StatusCodes.Status404NotFound,
            detail = $"No route or resource was found for {path}.",
            path,
            correlationId = http.TraceIdentifier,
            nextStep = "Check the discovery links for supported routes. Low-capability agents should start with /llms.txt or /site-map.",
            discovery = CreateDiscoveryLinks(),
            recovery = new[]
            {
                "Fetch /.well-known/ai-agent.json for the machine-readable capability catalog.",
                "Fetch /.well-known/openapi.json for typed API operations.",
                "Fetch /llms.txt for a text-first guide."
            }
        });
        return true;
    }

    private static async Task<bool> WriteMethodNotAllowedAsync(HttpContext http)
    {
        string path = GetRequestPath(http);
        string[] allowed = http.Response.Headers.Allow.ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        await WriteProblemJsonAsync(http, new
        {
            type = "https://carcinus.org/problems/method-not-allowed",
            title = "Method Not Allowed",
            status = StatusCodes.Status405MethodNotAllowed,
            detail = $"The requested method is not supported for {path}.",
            path,
            correlationId = http.TraceIdentifier,
            allowedMethods = allowed,
            nextStep = allowed.Length > 0
                ? $"Retry with one of: {string.Join(", ", allowed)}."
                : "Check /.well-known/openapi.json or /.well-known/ai-agent.json for supported methods.",
            discovery = CreateDiscoveryLinks()
        });
        return true;
    }

    private static async Task WriteProblemJsonAsync(HttpContext http, object payload)
    {
        http.Response.ContentType = "application/problem+json";
        string json = JsonSerializer.Serialize(payload);
        await http.Response.WriteAsync(json);
    }

    public static string GetRequestPath(HttpContext http)
    {
        return http.Items.TryGetValue("OriginalRequestPath", out object? originalPath)
            ? originalPath?.ToString() ?? http.Request.Path.ToString()
            : http.Request.Path.ToString();
    }
}
