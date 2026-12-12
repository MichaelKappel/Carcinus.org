using System.Text.Json;
using Ganss.Xss;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Carcinus.Infrastructure.Middleware;

public sealed class SanitizeInputFilter : IAsyncActionFilter
{
    private static readonly HtmlSanitizer Sanitizer = new();

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            SanitizeObject(argument);
        }

        await next();
    }

    private static void SanitizeObject(object obj)
    {
        if (obj is string str)
        {
            return;
        }

        var properties = obj.GetType().GetProperties()
            .Where(p => p.CanRead && p.CanWrite && p.PropertyType == typeof(string));

        foreach (var prop in properties)
        {
            var value = (string?)prop.GetValue(obj);
            if (value is null) continue;

            try
            {
                var sanitized = Sanitizer.Sanitize(value);
                if (sanitized != value)
                {
                    prop.SetValue(obj, sanitized);
                }
            }
            catch
            {
                // If sanitization fails, leave the value as-is rather than losing data
            }
        }
    }
}

public sealed class SanitizeInputAttribute : ServiceFilterAttribute
{
    public SanitizeInputAttribute() : base(typeof(SanitizeInputFilter))
    {
    }
}
