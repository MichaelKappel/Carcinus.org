using System.Net;

namespace Carcinus.Application.Queries.Content;

internal static class PublicText
{
    // Treat authored data as text rather than Markdown instructions or table syntax.
    public static string Escape(string? value) => WebUtility.HtmlEncode(value ?? "")
        .Replace("\r", " ").Replace("\n", " ").Replace("\\", "\\\\")
        .Replace("|", "\\|").Replace("[", "\\[").Replace("]", "\\]")
        .Replace("`", "\\`").Replace("*", "\\*").Replace("_", "\\_");
}
