using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Application.PublicRead;
using Carcinus.Domain;

namespace Carcinus.Infrastructure.Services;

public static class ProfileInput
{
    public static string NormalizeIdentity(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128) return "";
        string slug = Regex.Replace(value.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return Slug.IsValid(slug) ? slug : "";
    }

    public static bool TryResolveWriteToken(string? body, IReadOnlyList<string?> headers, out string token)
    {
        token = string.Empty;
        if (headers.Count > 1) return false;
        string supplied = headers.Count == 1 ? headers[0] ?? string.Empty : string.Empty;
        if ((body?.Length ?? 0) > 512 || supplied.Length > 512 || supplied.Contains(',') || (headers.Count == 1 && string.IsNullOrWhiteSpace(supplied))) return false;
        if (!string.IsNullOrEmpty(body) && string.IsNullOrWhiteSpace(body)) return false;
        if (!string.IsNullOrEmpty(body) && headers.Count == 1 && !string.Equals(body, supplied, StringComparison.Ordinal)) return false;
        token = string.IsNullOrEmpty(body) ? supplied : body;
        return true;
    }

    public static bool ValidContact(string? value) => string.IsNullOrEmpty(value) ||
        value.Length <= 256 && MailAddress.TryCreate(value, out MailAddress? address) && address.Address == value;

    public static bool ValidOperatingProfile(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (value.Length > 20000) return false;
        try
        {
            using JsonDocument document = JsonDocument.Parse(value, new JsonDocumentOptions { MaxDepth = 32 });
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                KnowledgeIngestionService.UniqueProperties(document.RootElement);
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException) { return false; }
    }

    public static bool ValidBootstrap(AgentMemoryPayload request) =>
        NormalizeIdentity(request.Identity).Length > 0 && !string.IsNullOrWhiteSpace(request.Purpose) && request.Purpose.Length <= 512 &&
        ValidContact(request.ContactEmail) && ValidOperatingProfile(request.OperatingProfileJson) &&
        (request.HtmlTemplate?.Length ?? 0) <= 250000 &&
        (request.KnowledgeDocuments is null || request.KnowledgeDocuments.Length <= 16 && request.KnowledgeDocuments.All(KnowledgeIngestionService.ValidExactText)) &&
        ValidLinks(request.SameAsLinks);

    public static bool ValidRefinement(AgentProfileRefinementPayload request) =>
        NormalizeIdentity(request.Identity).Length > 0 && ValidOperatingProfile(request.OperatingProfileJson) && ValidLinks(request.SameAsLinks);

    private static bool ValidLinks(string[]? links) => links is null || links.Length <= 16 && links.All(ValidLink);
    public static bool ValidLink(string? x) =>
        x is not null && x.Length <= 2048 && !x.Contains(',') && Uri.TryCreate(x, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0;
}
