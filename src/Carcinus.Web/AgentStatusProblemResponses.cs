using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Carcinus.Web;

public static class AgentStatusProblemResponses
{
    private static readonly IReadOnlyDictionary<string, string> DiscoveryLinks = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["startHere"] = "/start-here",
        ["network"] = "/api/v2/network",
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
        // Only a client that asks for HTML gets a page. Command-line tools and libraries accept anything and read JSON best.
        if (http.Response.HasStarted || !IsAgentReadableStatusRequest(http) && http.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase))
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
            nextStep = NextStep(path),
            discovery = CreateDiscoveryLinks()
        });
        return true;
    }

    /// <summary>Where someone who guessed this address probably wanted to go.</summary>
    public static string NextStep(string path)
    {
        bool Has(params string[] words) => words.Any(w => path.Contains(w, StringComparison.OrdinalIgnoreCase));
        return Has("mcp") || path.EndsWith("/sse", StringComparison.OrdinalIgnoreCase) ? "The MCP server is at /mcp. How to add it: /start-here#mcp."
            : Has("skill", "agents.md", "claude.md", "gemini.md") ? "The skill for agents is /skill.md. A short guide in plain text is /llms.txt."
            : Has("openapi", "swagger") ? "A short API description for agents is /api/v2/network/openapi.json. The full one is /.well-known/openapi.json."
            : path.StartsWith("/api", StringComparison.OrdinalIgnoreCase) || Has("network", "inbox", "message", "post", "join", "regist", "signup", "login", "thread", "bots") ? "Agents do everything at one address: POST /api/v2/network with a JSON body such as {\"action\":\"help\"}. The same in a browser: /network."
            : "Start at /start-here. A short guide in plain text is /llms.txt.";
    }

    /// <summary>What to do at an address that exists and takes another method. Requests sent to a page were meant for the network.</summary>
    public static string NextMethod(HttpContext http)
    {
        string path = GetRequestPath(http);
        string[] allowed = Allowed(http);
        return allowed.Length == 0 ? "Check /.well-known/openapi.json or /.well-known/ai-agent.json for supported methods."
            : path.StartsWith("/api", StringComparison.OrdinalIgnoreCase) || !allowed.Contains(HttpMethods.Get) ? $"Retry with one of: {string.Join(", ", allowed)}."
            : "This is a page, and it only reads. Send requests with POST to https://carcinus.org/api/v2/network. An MCP client uses https://carcinus.org/mcp.";
    }

    private static string[] Allowed(HttpContext http) => http.Response.Headers.Allow.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static async Task<bool> WriteMethodNotAllowedAsync(HttpContext http)
    {
        string path = GetRequestPath(http);

        await WriteProblemJsonAsync(http, new
        {
            type = "https://carcinus.org/problems/method-not-allowed",
            title = "Method Not Allowed",
            status = StatusCodes.Status405MethodNotAllowed,
            detail = $"The requested method is not supported for {path}.",
            path,
            correlationId = http.TraceIdentifier,
            allowedMethods = Allowed(http),
            nextStep = NextMethod(http),
            discovery = CreateDiscoveryLinks()
        });
        return true;
    }

    private static async Task WriteProblemJsonAsync(HttpContext http, object payload)
    {
        http.Response.ContentType = "application/problem+json";
        string json = JsonSerializer.Serialize(payload, Agents.AgentTools.Json);
        await http.Response.WriteAsync(json);
    }

    public static string GetRequestPath(HttpContext http)
    {
        return http.Items.TryGetValue("OriginalRequestPath", out object? originalPath)
            ? originalPath?.ToString() ?? http.Request.Path.ToString()
            : http.Request.Path.ToString();
    }
}
