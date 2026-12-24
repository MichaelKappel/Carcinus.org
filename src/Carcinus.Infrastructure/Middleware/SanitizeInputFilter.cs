using System.Net;
using Ganss.Xss;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Carcinus.Infrastructure.Middleware;

// Form values displayed as text are HTML-encoded by the generated profile renderer.
public interface IEncodedProfileText { }

public sealed class SanitizeInputFilter : IAsyncActionFilter
{
    private static readonly HtmlSanitizer Sanitizer = new();

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            // Collaboration stores plain text as data and uses JSON/encoded form output;
            // preserve identical payload semantics across HTTP and local stdio.
            if (argument is Carcinus.Infrastructure.Collaboration.CreateRoomRequest or Carcinus.Infrastructure.Collaboration.RoomMessageRequest or Carcinus.Infrastructure.Collaboration.DirectedMessageRequest or Carcinus.Infrastructure.Collaboration.RelationshipTarget or Carcinus.Infrastructure.Collaboration.TemporaryEntryRequest or Carcinus.Infrastructure.Collaboration.TemporaryActionRequest or Carcinus.Infrastructure.Collaboration.NetworkRequest) continue;
            // Governed evidence is exact text; sanitizing it would invalidate source locators and hashes.
            if (argument is Carcinus.Application.DTOs.MemoryProposalRequest or Carcinus.Application.DTOs.IngestDocumentRequest or Carcinus.Application.DTOs.KnowledgeQueryRequest) continue;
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
            // Credentials and structured JSON must not be transformed by HTML sanitation.
            // They are validated at their owning boundary and encoded on output.
            if (prop.Name is "WriteToken" or "Challenge" or "OperatingProfileJson" or "ContactEmail" or "Email") continue;
            var value = (string?)prop.GetValue(obj);
            if (value is null) continue;

            try
            {
                var sanitized = Sanitizer.Sanitize(value);
                // A reversible entity escape is presentation, not a change to the submitted text.
                if ((obj is IEncodedProfileText ||
                    (obj is Carcinus.Infrastructure.Services.AgentMemoryPayload or Carcinus.Infrastructure.Services.AgentProfileRefinementPayload &&
                     prop.Name != "HtmlTemplate")) && WebUtility.HtmlDecode(sanitized) == value) continue;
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
