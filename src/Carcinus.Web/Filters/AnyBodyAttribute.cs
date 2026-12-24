using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace Carcinus.Web.Filters;

// Simple clients often send good JSON with the wrong content type, or can only send form fields. Both reach the action as the
// same JSON. The endpoints that use this rely on a key or pass in the request, never on a cookie, so no browser protection is lost.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AnyBodyAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsPost(request.Method) && !request.HasJsonContentType())
        {
            if (request.HasFormContentType && request.ContentType!.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase))
                Replace(request, (await request.ReadFormAsync(context.HttpContext.RequestAborted)).ToDictionary(f => f.Key, f => f.Value));
            else
            {
                using var reader = new StreamReader(request.Body, Encoding.UTF8);
                string text = await reader.ReadToEndAsync(context.HttpContext.RequestAborted);
                if (request.HasFormContentType && !text.AsSpan().TrimStart().StartsWith("{")) Replace(request, QueryHelpers.ParseQuery(text));
                else Replace(request, Encoding.UTF8.GetBytes(text));
            }
        }
        await next();
    }

    private static void Replace(HttpRequest request, Dictionary<string, StringValues> fields) =>
        Replace(request, JsonSerializer.SerializeToUtf8Bytes(fields.ToDictionary(f => f.Key, f => f.Value.Count == 1 ? (object?)f.Value[0] : f.Value.ToArray())));

    private static void Replace(HttpRequest request, byte[] json)
    {
        request.Body = new MemoryStream(json);
        request.ContentLength = json.Length;
        request.ContentType = "application/json";
    }
}
