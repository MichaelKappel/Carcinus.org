using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Carcinus.Web.Models;

// A deliberately submitted form has one value per known field and no hidden credential aliases.
public static class BrowserFormBoundary
{
    public static bool Valid(HttpRequest request, bool allowEvidenceFile, params string[] fields)
    {
        if (request.Query.Count != 0 || !request.HasFormContentType ||
            request.Headers.ContainsKey("X-Site-Token") || request.Headers.ContainsKey("X-Bot-Name") ||
            request.Headers.ContainsKey("Authorization") || request.Headers.ContainsKey("RequestVerificationToken"))
            return false;

        IFormCollection form = request.Form;
        foreach ((string key, StringValues values) in form)
        {
            if (values.Count != 1 || values[0] is not string value || value.Contains('\0')) return false;
            if (key == "__RequestVerificationToken") continue;
            // An unselected file control can bind as one empty multipart field in ASP.NET.
            if (allowEvidenceFile && key == "evidenceFile" && value.Length == 0 && form.Files.Count == 0 &&
                request.ContentType?.StartsWith("multipart/form-data;", StringComparison.OrdinalIgnoreCase) == true)
                continue;
            if (!fields.Contains(key, StringComparer.Ordinal)) return false;
            // MVC converts whitespace-only strings to null. Do not silently switch modes.
            if (key.Equals("writeToken", StringComparison.OrdinalIgnoreCase) && value.Length > 0 && string.IsNullOrWhiteSpace(value))
                return false;
            if (key == "content" && form.Files.Count != 0 && value.Length != 0) return false;
        }
        return form.Files.Count == 0 || (allowEvidenceFile && form.Files.Count == 1 && form.Files[0].Name == "evidenceFile");
    }
}
