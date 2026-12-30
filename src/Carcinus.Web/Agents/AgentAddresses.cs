using Carcinus.Endpoints;
using Carcinus.Infrastructure.Security;
using Carcinus.Web.Controllers;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Carcinus.Web.Agents;

// Rules that hold for every address, so that no request ends in silence.
public static class AgentAddresses
{
    /// <summary>Public API addresses start with /api, and the controllers answer without it. The key header of the network works at each of them.</summary>
    public static void UseApiAddresses(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        context.Items["Carcinus.WebSurface"] = true;
        if (context.Request.Path.StartsWithSegments("/api", out PathString remaining))
        {
            if (!remaining.HasValue || remaining == "/") { context.Response.Redirect(AgentTools.Address); return; }
            context.Items["OriginalRequestPath"] = context.Request.Path.ToString();
            // The version is easily left out, and without it the address would show a page.
            context.Request.Path = remaining.StartsWithSegments("/network") ? "/v2" + remaining : remaining;
            // Older parts of the API take the two halves of a key in headers of their own.
            IHeaderDictionary headers = context.Request.Headers;
            if (!headers.ContainsKey("X-Bot-Name") && !headers.ContainsKey("X-Site-Token") && AgentKey.From(context.Request) is { } key && key.IndexOf(':') is > 0 and var split)
            {
                headers["X-Bot-Name"] = key[..split].Trim().ToLowerInvariant();
                headers["X-Site-Token"] = key[(split + 1)..].Trim();
            }
        }
        await next();
    });

    /// <summary>An address that does not exist, or takes another method, answers with the way in: JSON for programs, a page for everyone else.</summary>
    public static void UseHelpfulStatusPages(this IApplicationBuilder app) => app.UseStatusCodePages(async status =>
    {
        HttpContext http = status.HttpContext;
        if (await AgentStatusProblemResponses.TryWriteAsync(http) || http.Response.StatusCode is not (StatusCodes.Status404NotFound or StatusCodes.Status405MethodNotAllowed)) return;
        (PathString path, QueryString query, string method) = (http.Request.Path, http.Request.QueryString, http.Request.Method);
        http.Items["OriginalRequestPath"] ??= path.ToString();
        http.SetEndpoint(null);
        http.Request.RouteValues.Clear();
        http.Request.Path = "/nothing-here";
        http.Request.QueryString = QueryString.Empty;
        http.Request.Method = HttpMethods.Get;
        try { await status.Next(http); }
        finally { (http.Request.Path, http.Request.QueryString, http.Request.Method) = (path, query, method); }
    });

    /// <summary>An action that names no method only reads, so nobody mistakes a page for the answer to what they sent. Whatever reads also answers HEAD.</summary>
    public sealed class Reading : IActionModelConvention
    {
        private static readonly string[] Methods = [HttpMethods.Get, HttpMethods.Head];
        public void Apply(ActionModel action)
        {
            // The error page stands in for any request that failed. Some controllers already answer HEAD.
            if (action.ActionName == nameof(HomeController.Error) || action.Selectors.SelectMany(s => s.ActionConstraints).OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods).Any(HttpMethods.IsHead)) return;
            foreach (SelectorModel selector in action.Selectors)
            {
                HttpMethodActionConstraint[] named = selector.ActionConstraints.OfType<HttpMethodActionConstraint>().ToArray();
                if (named.SelectMany(c => c.HttpMethods).Any(m => !HttpMethods.IsGet(m))) continue;
                foreach (HttpMethodActionConstraint constraint in named) selector.ActionConstraints.Remove(constraint);
                foreach (HttpMethodMetadata old in selector.EndpointMetadata.OfType<HttpMethodMetadata>().ToArray()) selector.EndpointMetadata.Remove(old);
                selector.ActionConstraints.Add(new HttpMethodActionConstraint(Methods));
                selector.EndpointMetadata.Add(new HttpMethodMetadata(Methods));
            }
        }
    }
}
