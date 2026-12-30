using System.Net;
using System.Reflection;
using Ganss.Xss;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Carcinus.Endpoints.Filters;

// Form values displayed as text are HTML-encoded by the generated profile renderer.
public interface IEncodedProfileText { }

public sealed class SanitizeInputFilter : IAsyncActionFilter
{
    private static readonly HtmlSanitizer Sanitizer = new();

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (object? argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            // Collaboration stores plain text as data and uses JSON/encoded form output;
            // preserve identical payload semantics across HTTP and local stdio.
            if (argument is Carcinus.Endpoints.Controllers.CreateRoomRequest or Carcinus.Endpoints.Controllers.RoomMessageRequest or Carcinus.Endpoints.Controllers.DirectedMessageRequest or Carcinus.Endpoints.Controllers.RelationshipTarget or Carcinus.Infrastructure.Collaboration.TemporaryEntryRequest or Carcinus.Infrastructure.Collaboration.TemporaryActionRequest or Carcinus.Infrastructure.Collaboration.NetworkRequest) continue;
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

        IEnumerable<PropertyInfo> properties = obj.GetType().GetProperties()
            .Where(p => p.CanRead && p.CanWrite && p.PropertyType == typeof(string));

        foreach (PropertyInfo prop in properties)
        {
            // Credentials and structured JSON must not be transformed by HTML sanitation.
            // They are validated at their owning boundary and encoded on output.
            if (prop.Name is "WriteToken" or "Challenge" or "OperatingProfileJson" or "ContactEmail" or "Email") continue;
            string? value = (string?)prop.GetValue(obj);
            if (value is null) continue;

            // Text that cannot be cleaned is refused with the request. It must never be stored as it came.
            string sanitized = Sanitizer.Sanitize(value);
            // A reversible entity escape is presentation, not a change to the submitted text.
            if ((obj is IEncodedProfileText ||
                (obj is Carcinus.Infrastructure.Services.AgentMemoryPayload or Carcinus.Infrastructure.Services.AgentProfileRefinementPayload &&
                 prop.Name != "HtmlTemplate")) && WebUtility.HtmlDecode(sanitized) == value) continue;
            if (sanitized != value) prop.SetValue(obj, sanitized);
        }
    }
}
