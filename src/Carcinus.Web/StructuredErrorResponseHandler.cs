using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;

namespace Carcinus.Web;

public sealed class StructuredErrorResponseHandler : IExceptionHandler
{
    public async ValueTask<Boolean> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        ctx.Response.StatusCode = 500;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            errorCode = "SERVER_ERROR",
            title = "Server Error",
            detail = "An unexpected error occurred.",
            statusCode = 500,
            timestampUtc = DateTime.UtcNow.ToString("O")
        }), ct);
        return true;
    }
}
