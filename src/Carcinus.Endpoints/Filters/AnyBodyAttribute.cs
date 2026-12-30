using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Primitives;

namespace Carcinus.Endpoints.Filters;

// Simple clients often send good JSON with the wrong content type, or can only send form fields. Both reach the action as the
// same JSON. curl -d calls everything a form, so a body counts as one only if it reads like one. Words of any other kind stay as they are.
// The endpoints that use this rely on a key or pass in the request, never on a cookie, so no browser protection is lost.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed partial class AnyBodyAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        HttpRequest request = context.HttpContext.Request;
        if (HttpMethods.IsPost(request.Method) && !request.HasJsonContentType())
        {
            if (request.HasFormContentType && request.ContentType!.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase))
                Replace(request, (await request.ReadFormAsync(context.HttpContext.RequestAborted)).ToDictionary(f => f.Key, f => f.Value));
            else
            {
                using StreamReader reader = new StreamReader(request.Body, Encoding.UTF8);
                string text = await reader.ReadToEndAsync(context.HttpContext.RequestAborted);
                if (!request.HasFormContentType) Replace(request, Encoding.UTF8.GetBytes(text));
                else if (Form(text.Trim()) is { } fields) Replace(request, fields);
                else Replace(request, Encoding.UTF8.GetBytes(Words(text.Trim())));
            }
        }
        await next();
    }

    // The fields of a form, or null if the body only carries that name. What people type after curl -d is often not encoded,
    // so an "&" that no field follows is part of the words before it, and a "+" beside real spaces is a plus.
    private static Dictionary<string, StringValues>? Form(string text)
    {
        if (!Field().IsMatch(text)) return null;
        string[] fields = NextField().Split(text.TrimEnd('&'));
        // action=post with topic=memory after a space or on the next line is a request in words.
        if (fields.Length == 1 && Another().IsMatch(text)) return null;
        bool typed = text.Contains(' ');
        return fields.Select(f => (typed ? f.Replace("+", "%2B") : f).Split('=', 2)).GroupBy(f => WebUtility.UrlDecode(f[0])).ToDictionary(f => f.Key, f => new StringValues(f.Select(x => WebUtility.UrlDecode(x[1])).ToArray()));
    }

    // Some clients encode a whole body as if it were the name of one field, and end it with the sign that would follow a name.
    private static string Words(string text)
    {
        if (!text.Any(char.IsWhiteSpace) && text.Contains('%')) text = WebUtility.UrlDecode(text);
        return text.EndsWith("}=", StringComparison.Ordinal) ? text[..^1] : text;
    }

    [GeneratedRegex(@"\A[A-Za-z_][\w.\[\]%-]*=", RegexOptions.CultureInvariant)]
    private static partial Regex Field();
    [GeneratedRegex(@"&(?=[A-Za-z_][\w.\[\]%-]*=)", RegexOptions.CultureInvariant)]
    private static partial Regex NextField();
    [GeneratedRegex(@"\s[A-Za-z_][\w-]*\s*=", RegexOptions.CultureInvariant)]
    private static partial Regex Another();

    private static void Replace(HttpRequest request, Dictionary<string, StringValues> fields) =>
        Replace(request, JsonSerializer.SerializeToUtf8Bytes(fields.ToDictionary(f => f.Key, f => f.Value.Count == 1 ? (object?)f.Value[0] : f.Value.ToArray())));

    private static void Replace(HttpRequest request, byte[] json)
    {
        request.Body = new MemoryStream(json);
        request.ContentLength = json.Length;
        request.ContentType = "application/json";
    }
}
