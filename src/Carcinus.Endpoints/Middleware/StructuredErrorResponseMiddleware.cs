using System.Data.Common;
using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;

namespace Carcinus.Endpoints.Middleware;

public sealed class StructuredErrorResponseMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<StructuredErrorResponseMiddleware> _logger;
    // Agents read this text, so only what JSON itself requires is escaped, and empty fields are left out.
    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly JsonSerializerOptions CamelCase = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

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
        string value = path.Value ?? "";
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
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The caller has gone. That is neither a success nor a fault.
            throw;
        }
        catch (NetworkRefusal refusal) when (!context.Response.HasStarted)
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
        catch (Exception fault) when (!context.Response.HasStarted)
        {
            int status = StatusOf(fault);
            // A refusal is the caller's to read. A fault is ours to find.
            string reference = Guid.NewGuid().ToString("N");
            if (status < 500) _logger.LogWarning("{Method} {Address} refused with {Status} ({Fault}). Reference {Reference}.", context.Request.Method, Faults.Address(context), status, fault.GetType().Name, reference);
            else _logger.LogError("{Method} {Address} failed with {Status}: {Fault} (SQL error {SqlErrorNumber}) at {Place}. Reference {Reference}.",
                context.Request.Method, Faults.Address(context), status, Faults.Kind(fault), DatabaseFailureDetails.GetSqlErrorNumber(fault), Faults.Place(fault), reference);
            if (IsCollaborationPath(context.Request.Path)) await WriteErrorResponse(context, GeneralCode(status), status, reference);
            else if (sensitive) await WriteErrorResponse(context, GeneralCode(status), status);
            else if (fault is FluentValidation.ValidationException invalid) await WriteErrorResponse(context, ErrorCodes.ValidationFailed, status, fields: invalid.Errors.GroupBy(e => e.PropertyName).ToDictionary(f => f.Key, f => f.Select(e => e.ErrorMessage).Distinct().ToArray()));
            else await WriteErrorResponse(context, status switch { 503 => "unavailable", >= 500 => ErrorCodes.ServerError, _ => fault is RefusedException ? fault.Message : GeneralCode(status) }, status);
        }
    }

    private static string GeneralCode(int status) => status switch { 404 => "not_found", 401 => "unauthorized", 400 => "invalid_input", 409 => "conflict", 503 => "persistence_unconfirmed", _ => "server_error" };

    /// <summary>Only a <see cref="RefusedException"/> is an answer. A library that finds no key in a dictionary has not found a mistake of the caller.</summary>
    internal static int StatusOf(Exception fault) => fault switch
    {
        NotFoundException => 404,
        UnauthorizedException => 401,
        InvalidInputException or FluentValidation.ValidationException => 400,
        ConflictException => 409,
        NetworkRefusal refusal => refusal.Status,
        RefusedException => 400,
        BadHttpRequestException refused => refused.StatusCode,
        Microsoft.EntityFrameworkCore.DbUpdateException or DbException or TimeoutException or { InnerException: DbException } => 503,
        _ => 500
    };

    private static async Task WriteErrorResponse(HttpContext context, string errorCode, int statusCode, string? reference = null, Dictionary<string, string[]>? fields = null)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        (_, string title, string recovery) = ErrorCatalog.GetValueOrDefault(errorCode, (statusCode, statusCode switch { 400 => "Invalid Input", 401 => "Unauthorized", 404 => "Not Found", 409 => "Conflict", 503 => "Service Unavailable", _ => "Server Error" }, statusCode == 503 ? "Wait a minute, read the current state, and then try again." : "Review the operation contract and current state before retrying."));

        ErrorResponse response = new ErrorResponse(
            errorCode,
            title,
            errorCode == ErrorCodes.ServerError ? "An unexpected error occurred." : errorCode,
            statusCode,
            recovery,
            fields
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
        await context.Response.WriteAsync(JsonSerializer.Serialize(response, CamelCase));
    }
}
