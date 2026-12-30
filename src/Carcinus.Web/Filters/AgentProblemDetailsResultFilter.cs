using System.Text.Json;
using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Carcinus.Web.Filters;

public sealed class AgentProblemDetailsResultFilter : IAsyncResultFilter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (!TryCreateProblem(context.HttpContext, context.Result, out int statusCode, out IDictionary<string, object?>? problem))
        {
            await next();
            return;
        }

        ObjectResult result = new ObjectResult(problem)
        {
            StatusCode = statusCode
        };
        result.ContentTypes.Add("application/problem+json");
        context.Result = result;

        await next();
    }

    private static bool TryCreateProblem(HttpContext http, IActionResult result, out int statusCode, out IDictionary<string, object?>? problem)
    {
        statusCode = GetStatusCode(result) ?? 0;
        problem = null;

        if (statusCode < StatusCodes.Status400BadRequest)
            return false;

        if (!AgentStatusProblemResponses.IsAgentReadableStatusRequest(http))
            return false;

        string path = AgentStatusProblemResponses.GetRequestPath(http);
        if (IsUaixPath(path) || IsAlreadyProblemResult(result))
            return false;

        ErrorPayload errorPayload = ExtractErrorPayload(result);
        ProblemMetadata metadata = DescribeStatus(statusCode);
        bool includeOriginalPayload = ShouldIncludeOriginalPayload(statusCode);
        string detail = !includeOriginalPayload || string.IsNullOrWhiteSpace(errorPayload.Detail)
            ? metadata.DefaultDetail.Replace("{path}", path, StringComparison.Ordinal)
            : errorPayload.Detail;

        problem = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["type"] = metadata.Type,
            ["title"] = metadata.Title,
            ["status"] = statusCode,
            ["detail"] = detail,
            ["path"] = path,
            ["correlationId"] = http.TraceIdentifier,
            ["nextStep"] = metadata.NextStep,
            ["discovery"] = AgentStatusProblemResponses.CreateDiscoveryLinks()
        };

        // Preserve public-read clients' code and null data without reflecting a response body.
        if (result is JsonResult { Value: IPublicReadOutcome outcome })
        {
            problem["code"] = outcome.Code;
            problem["data"] = null;
        }

        if (errorPayload.Extensions is not null && includeOriginalPayload)
            problem["errors"] = errorPayload.Extensions;

        // A refusal that names its own code and next step knows more than the general advice for its status.
        if (includeOriginalPayload && errorPayload.Extensions is Dictionary<string, JsonElement> own)
            foreach (string name in new[] { "code", "nextStep" })
                if (own.TryGetValue(name, out JsonElement said) && said.ValueKind == JsonValueKind.String && said.GetString() is { Length: > 0 } text) problem[name] = text;

        string retryAfter = http.Response.Headers["Retry-After"].ToString();
        if (statusCode == StatusCodes.Status429TooManyRequests && !string.IsNullOrWhiteSpace(retryAfter))
            problem["retryAfter"] = retryAfter;

        return true;
    }

    private static int? GetStatusCode(IActionResult result)
    {
        return result switch
        {
            JsonResult { Value: IPublicReadOutcome } json => json.StatusCode,
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null
        };
    }

    private static bool IsUaixPath(string path)
    {
        return path.StartsWith("/api/uai", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/api/v2/uai", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/uai", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAlreadyProblemResult(IActionResult result)
    {
        if (result is not ObjectResult { Value: { } value })
            return false;

        if (value is ProblemDetails)
            return true;

        try
        {
            JsonElement json = JsonSerializer.SerializeToElement(value, JsonOptions);
            return json.ValueKind == JsonValueKind.Object &&
                   json.TryGetProperty("type", out _) &&
                   json.TryGetProperty("status", out _);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return false;
        }
    }

    private static ErrorPayload ExtractErrorPayload(IActionResult result)
    {
        if (result is not ObjectResult { Value: { } value })
            return new ErrorPayload(null, null);

        if (value is string message)
            return new ErrorPayload(message, null);

        try
        {
            JsonElement json = JsonSerializer.SerializeToElement(value, JsonOptions);
            return json.ValueKind switch
            {
                JsonValueKind.Object => ExtractObjectPayload(json),
                JsonValueKind.String => new ErrorPayload(json.GetString(), null),
                _ => new ErrorPayload(json.ToString(), json.Clone())
            };
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return new ErrorPayload(value.ToString(), null);
        }
    }

    private static ErrorPayload ExtractObjectPayload(JsonElement json)
    {
        string? detail = TryGetString(json, "detail") ??
                         TryGetString(json, "error") ??
                         TryGetString(json, "message") ??
                         TryGetString(json, "title");

        Dictionary<string, JsonElement>? extensions = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
            json.GetRawText(),
            JsonOptions);

        return new ErrorPayload(detail, extensions);
    }

    private static string? TryGetString(JsonElement json, string propertyName)
    {
        return json.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool ShouldIncludeOriginalPayload(int statusCode)
    {
        return statusCode < StatusCodes.Status500InternalServerError;
    }

    private static ProblemMetadata DescribeStatus(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status400BadRequest => new ProblemMetadata(
                "https://carcinus.org/problems/validation-failed",
                "Validation Failed",
                "Check required parameters, JSON body fields, and the OpenAPI contract, then retry.",
                "The request did not pass validation."),
            StatusCodes.Status401Unauthorized => new ProblemMetadata(
                "https://carcinus.org/problems/unauthorized",
                "Unauthorized",
                "Provide the documented token or use a public read endpoint discovered from the agent manifest.",
                "The request is missing valid authorization."),
            StatusCodes.Status403Forbidden => new ProblemMetadata(
                "https://carcinus.org/problems/forbidden",
                "Forbidden",
                "Verify ownership, consent, and write-token scope before retrying.",
                "The requested operation is not permitted."),
            StatusCodes.Status404NotFound => new ProblemMetadata(
                "https://carcinus.org/problems/not-found",
                "Not Found",
                "Check the discovery links for supported resources and routes.",
                "No route or resource was found for {path}."),
            StatusCodes.Status409Conflict => new ProblemMetadata(
                "https://carcinus.org/problems/conflict",
                "Conflict",
                "Inspect the response payload and retry with a non-conflicting resource identifier or state.",
                "The request conflicts with existing server state."),
            StatusCodes.Status422UnprocessableEntity => new ProblemMetadata(
                "https://carcinus.org/problems/validation-failed",
                "Validation Failed",
                "Correct the semantic validation issue and retry with the same endpoint contract.",
                "The request is syntactically valid but cannot be processed."),
            StatusCodes.Status429TooManyRequests => new ProblemMetadata(
                "https://carcinus.org/problems/rate-limit-exceeded",
                "Rate Limit Exceeded",
                "Back off, respect Retry-After or RateLimit headers when present, and retry later.",
                "The request exceeded the current rate limit."),
            StatusCodes.Status502BadGateway => new ProblemMetadata(
                "https://carcinus.org/problems/upstream-unavailable",
                "Upstream Request Failed",
                "Retry later or use a cached/local input path if available.",
                "An upstream dependency could not complete the request."),
            StatusCodes.Status503ServiceUnavailable => new ProblemMetadata(
                "https://carcinus.org/problems/service-unavailable",
                "Service Unavailable",
                "Retry after the service recovers and check /api/health for current availability.",
                "The service is temporarily unavailable."),
            _ when statusCode >= StatusCodes.Status500InternalServerError => new ProblemMetadata(
                "https://carcinus.org/problems/server-error",
                "Server Error",
                "Use the correlation id for support or retry after checking /api/health.",
                "The server could not complete the request."),
            _ => new ProblemMetadata(
                "https://carcinus.org/problems/request-failed",
                "Request Failed",
                "Inspect the status code, response payload, and discovery contracts before retrying.",
                "The request failed.")
        };
    }

    private sealed record ErrorPayload(string? Detail, object? Extensions);

    private sealed record ProblemMetadata(string Type, string Title, string NextStep, string DefaultDetail);
}
