using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web;

public sealed class KeyNotFoundExceptionHandler : IExceptionHandler
{
    public async ValueTask<Boolean> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is not KeyNotFoundException) return false;
        ctx.Response.StatusCode = 404;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Not found", detail = ex.Message }), ct);
        return true;
    }
}

public sealed class UnauthorizedExceptionHandler : IExceptionHandler
{
    public async ValueTask<Boolean> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is not UnauthorizedAccessException) return false;
        ctx.Response.StatusCode = 401;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Unauthorized", detail = "Valid write token required" }), ct);
        return true;
    }
}
