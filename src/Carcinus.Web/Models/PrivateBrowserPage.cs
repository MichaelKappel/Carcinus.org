using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Carcinus.Web.Models;

// Credential-entry forms and their receipts use no script, third-party resources or framing.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class PrivateBrowserPage : Attribute, IAlwaysRunResultFilter
{
    /// <summary>One other address that this response may lead to after a form, set by the action.</summary>
    public const string FormTarget = "Carcinus.FormTarget";
    // Antiforgery and model binding can short-circuit before the action runs.
    /// <summary>True for a page that runs the site's own script and style files. Nothing inline runs, and nothing comes from elsewhere.</summary>
    public bool OwnFiles { get; init; }
    public void OnResultExecuting(ResultExecutingContext context) => Apply(context.HttpContext.Response, OwnFiles);
    public void OnResultExecuted(ResultExecutedContext context) { }

    public static void Apply(HttpResponse response, bool ownFiles = false)
    {
        response.Headers["Cache-Control"] = "no-store";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        response.Headers["X-Frame-Options"] = "DENY";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Content-Security-Policy"] = "default-src 'none'; " + (ownFiles ? "script-src 'self'; style-src 'self'; connect-src 'self'; img-src 'self'" : "style-src 'unsafe-inline'") + "; form-action 'self'" + (response.HttpContext.Items[FormTarget] is string target ? " " + target : "") + "; base-uri 'none'; frame-ancestors 'none'";
    }
}
