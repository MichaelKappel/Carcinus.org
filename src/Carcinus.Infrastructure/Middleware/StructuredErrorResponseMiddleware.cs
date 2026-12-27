using System.Net;
using System.Text.Json;
using Carcinus.Application.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Middleware;

public sealed class StructuredErrorResponseMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<StructuredErrorResponseMiddleware> _logger;
    // Agents read this text, so only what JSON itself requires is escaped, and empty fields are left out.
    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly Dictionary<string, (int StatusCode, string Title, string Recovery)> ErrorCatalog = new()
    {
        [ErrorCodes.BotNotFound] = (404, "Bot Not Found", "Verify the bot name and try again, or register a new bot at POST /api/bots."),
        [ErrorCodes.BotAlreadyExists] = (409, "Bot Already Exists", "Choose a different bot name. Bot names must be unique."),
        [ErrorCodes.SiteNotFound] = (404, "Site Not Found", "Verify the site ID and try again."),
        [ErrorCodes.SiteNotPublished] = (400, "Site Not Published", "Publish the site first using POST /api/sites/{siteId}/publish."),
        [ErrorCodes.InvalidWriteToken] = (401, "Invalid Write Token", "Provide the correct write token in the request body. Write tokens are case-sensitive."),
        [ErrorCodes.InvalidBotName] = (400, "Invalid Bot Name", "Bot names must be 3-128 characters, alphanumeric with hyphens and underscores only."),
        [ErrorCodes.ValidationFailed] = (400, "Validation Failed", "Check the request body for missing or invalid fields."),
        [ErrorCodes.RateLimitExceeded] = (429, "Rate Limit Exceeded", "You have exceeded the rate limit. Wait and retry."),
        [ErrorCodes.UnauthorizedAgent] = (403, "Unauthorized Agent", "Your agent is not authorized to access this resource."),
        [ErrorCodes.SiteNotFoundRollback] = (404, "Site Version Not Found", "No version of the site exists at the specified timestamp.")
    };

    public StructuredErrorResponseMiddleware(RequestDelegate next, ILogger<StructuredErrorResponseMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    internal static bool IsCollaborationPath(PathString path)
    {
        var value = path.Value ?? "";
        if (value.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) value = value[4..];
        return value.StartsWith("/v2/network", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/network", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/v2/meetings", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/v2/temporary-meetings", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/collaboration", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/meetings", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/v2/collaboration", StringComparison.OrdinalIgnoreCase) || (value.StartsWith("/v2/bots/", StringComparison.OrdinalIgnoreCase) && new[] { "/messages", "/relationships", "/webhooks" }.Any(x => value.Contains(x, StringComparison.OrdinalIgnoreCase)));
    }

    private static bool IsEvidencePath(PathString path)
    {
        string value = path.ToString();
        if (value.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) value = value[4..];
        return value.StartsWith("/agent-access/evidence", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/profile-microsite/create", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/ai/memory", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/ai/export", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/ai/handoff", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/memory/submit", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/uai/v1", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/v2/uai", StringComparison.OrdinalIgnoreCase) ||
            (value.StartsWith("/v2/personas/", StringComparison.OrdinalIgnoreCase) && value.Contains("/knowledge", StringComparison.OrdinalIgnoreCase));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        bool sensitive = IsCollaborationPath(context.Request.Path) || IsEvidencePath(context.Request.Path);
        if (sensitive) context.Response.OnStarting(() => { context.Response.Headers.CacheControl = "no-store"; return Task.CompletedTask; });
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (sensitive && context.RequestAborted.IsCancellationRequested)
        {
            // No success or automatic retry on caller cancellation.
            throw;
        }
        catch (Carcinus.Application.Network.NetworkRefusal refusal) when (!context.Response.HasStarted)
        {
            // An expected answer with its own next step. It never carries submitted text or a token.
            context.Response.StatusCode = refusal.Status;
            await context.Response.WriteAsJsonAsync(new
            {
                type = "https://carcinus.org/problems/" + refusal.Code.Replace('_', '-'), title = refusal.Code.Replace('_', ' '),
                status = refusal.Status, detail = refusal.Detail, code = refusal.Code, nextStep = refusal.NextStep,
                @try = refusal.Try.Length == 0 ? null : refusal.Try.Select(t => t.Flat()), room = refusal.Room
            }, Readable, contentType: "application/problem+json", cancellationToken: context.RequestAborted);
        }
        catch (Exception ex) when (sensitive && !context.Response.HasStarted)
        {
            // Never log exception text, request bodies or tokens on this boundary.
            int status = ex switch { KeyNotFoundException => 404, UnauthorizedAccessException => 401, ArgumentException => 400, Microsoft.EntityFrameworkCore.DbUpdateException or System.Data.Common.DbException => 503, InvalidOperationException => 409, _ => 500 };
            string code = status switch { 404 => "not_found", 401 => "unauthorized", 400 => "invalid_input", 409 => "conflict", 503 => "persistence_unconfirmed", _ => "server_error" };
            if (IsCollaborationPath(context.Request.Path))
            {
                // Generate a server reference, never copy a caller-supplied ID into logs.
                var reference = Guid.NewGuid().ToString("N");
                _logger.LogWarning("Collaboration failure {Reference} {ExceptionType} HTTP {Status}", reference, ex.GetType().Name, status);
                await WriteErrorResponse(context, code, status, reference);
                return;
            }
            _logger.LogWarning("Private operation failed with status {Status}", status);
            await WriteErrorResponse(context, code, status);
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogWarning(ex, "Resource not found");
            await WriteErrorResponse(context, ex.Message, 404);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access");
            await WriteErrorResponse(context, ex.Message, 401);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation");
            await WriteErrorResponse(context, ex.Message, 409);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid argument");
            await WriteErrorResponse(context, ex.Message, 400);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            await WriteErrorResponse(context, ErrorCodes.ServerError, 500);
        }
    }

    private static async Task WriteErrorResponse(HttpContext context, string errorCode, int statusCode, string? reference = null)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var (_, title, recovery) = ErrorCatalog.GetValueOrDefault(errorCode, (statusCode, statusCode switch { 400 => "Invalid Input", 401 => "Unauthorized", 404 => "Not Found", 409 => "Conflict", 503 => "Service Unavailable", _ => "Server Error" }, "Review the operation contract and current state before retrying."));

        var response = new ErrorResponse(
            errorCode,
            title,
            errorCode == ErrorCodes.ServerError ? "An unexpected error occurred." : errorCode,
            statusCode,
            recovery
        );

        if (reference != null)
        {
            await context.Response.WriteAsJsonAsync(new
            {
                response.ErrorCode, response.Title, response.Detail, response.StatusCode, response.RecoveryInstructions,
                response.ValidationErrors, status = statusCode, correlationId = reference
            }, options: null, contentType: "application/problem+json", cancellationToken: context.RequestAborted);
            return;
        }
        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
