using Carcinus.Domain;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Carcinus.Application.PublicRead;

public sealed partial class PublicReadService(IPublicSiteReadRepository sites, IPublicTemplateIndex templates, PublicReadOrigin origin)
{
    private const int MaxTemplateCount = 64;
    private const int MaxIndexBytes = 65536;

    public static PublicReadOrigin ParseOrigin(string? configuredOrigin)
    {
        string value = configuredOrigin ?? "https://carcinus.org";
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ||
            uri.Host.Length == 0 || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/" ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ArgumentException("Web:BaseUrl must be a trusted HTTPS origin (HTTP only for loopback).", nameof(configuredOrigin));
        return new PublicReadOrigin(uri);
    }

    public async Task<PublicReadResult<PublicSitePage>> ListSitesAsync(int offset, int limit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (offset < 0 || offset > PublicReadCatalog.MaxOffset || limit < 1 || limit > PublicReadCatalog.MaxPageSize)
            return PublicReadResult<PublicSitePage>.Failure("invalid_input");
        try
        {
            IReadOnlyList<PublicSiteCandidate> candidates = await sites.ListAsync(offset, limit + 1, ct);
            ct.ThrowIfCancellationRequested();
            PublicSiteMetadata[] items = candidates.Take(limit).Where(IsPublic).Select(Project).ToArray();
            bool more = candidates.Count > limit;
            int? nextOffset = more && offset + limit <= PublicReadCatalog.MaxOffset ? offset + limit : null;
            return PublicReadResult<PublicSitePage>.Retrieved(new(items, nextOffset, more && nextOffset is null));
        }
        catch (PublicReadUnavailableException)
        {
            ct.ThrowIfCancellationRequested();
            return PublicReadResult<PublicSitePage>.Failure("unavailable");
        }
    }

    public async Task<PublicReadResult<PublicSiteMetadata[]>> FindSitesAsync(string term, CancellationToken ct)
    {
        try { return PublicReadResult<PublicSiteMetadata[]>.Retrieved((await sites.SearchAsync(term, 50, ct)).Where(IsPublic).Select(Project).ToArray()); }
        catch (PublicReadUnavailableException) { return PublicReadResult<PublicSiteMetadata[]>.Failure("unavailable"); }
    }

    // Nobody waits on this list, so an outage shows it empty instead of failing the page around it.
    public async Task<PublicSiteMetadata[]> NewestSitesAsync(DateTime since, int count, CancellationToken ct)
    {
        try { return (await sites.NewestAsync(since, count, ct)).Where(IsPublic).Select(Project).ToArray(); }
        catch (PublicReadUnavailableException) { return []; }
    }

    /// <summary>Pages that changed at this time or later, the oldest change first. Empty during an outage, like the list above.</summary>
    public async Task<PublicSiteMetadata[]> ChangedSitesAsync(DateTime since, int count, CancellationToken ct)
    {
        try { return (await sites.ChangedAsync(since, count, ct)).Where(IsPublic).Select(Project).ToArray(); }
        catch (PublicReadUnavailableException) { return []; }
    }

    public async Task<PublicReadResult<PublicSiteMetadata>> GetSiteAsync(string? slug, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // Normalize only case and surrounding whitespace; never accept path syntax or decode twice.
        if (slug is null || slug.Length > 128)
            return PublicReadResult<PublicSiteMetadata>.Failure("invalid_input");
        string normalized = slug.Trim().ToLowerInvariant();
        if (!Slug.IsValid(normalized)) return PublicReadResult<PublicSiteMetadata>.Failure("invalid_input");
        try
        {
            IReadOnlyList<PublicSiteCandidate> candidates = await sites.FindAsync(normalized, ct);
            ct.ThrowIfCancellationRequested();
            if (candidates.Count != 1 || !IsPublic(candidates[0]) || !string.Equals(candidates[0].Slug, normalized, StringComparison.Ordinal))
                return PublicReadResult<PublicSiteMetadata>.Failure("not_found");
            return PublicReadResult<PublicSiteMetadata>.Retrieved(Project(candidates[0]));
        }
        catch (PublicReadUnavailableException)
        {
            ct.ThrowIfCancellationRequested();
            return PublicReadResult<PublicSiteMetadata>.Failure("unavailable");
        }
    }

    // Content is intentionally not part of the metadata/MCP result contract.
    public async Task<PublicReadResult<PublishedSiteContent>> GetContentAsync(string? slug, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (slug is null || slug.Length > 128) return PublicReadResult<PublishedSiteContent>.Failure("invalid_input");
        string normalized = slug.Trim().ToLowerInvariant();
        if (!Slug.IsValid(normalized)) return PublicReadResult<PublishedSiteContent>.Failure("invalid_input");
        try
        {
            IReadOnlyList<PublicSiteContentCandidate> rows = await sites.FindContentAsync(normalized, ct);
            ct.ThrowIfCancellationRequested();
            if (rows.Count != 1 || !IsPublic(rows[0].Metadata) || !string.Equals(rows[0].Metadata.Slug, normalized, StringComparison.Ordinal))
                return PublicReadResult<PublishedSiteContent>.Failure("not_found");
            return PublicReadResult<PublishedSiteContent>.Retrieved(new(Project(rows[0].Metadata), rows[0].Html, rows[0].Markdown));
        }
        catch (PublicReadUnavailableException)
        {
            ct.ThrowIfCancellationRequested();
            return PublicReadResult<PublishedSiteContent>.Failure("unavailable");
        }
    }

    public async Task<PublicReadResult<PublicTemplateMetadata[]>> ListTemplatesAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            using Stream? stream = templates.Open();
            if (stream is null) return PublicReadResult<PublicTemplateMetadata[]>.Failure("unavailable");
            byte[] buffer = new byte[MaxIndexBytes + 1];
            int length = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken: ct);
            if (length > MaxIndexBytes) return PublicReadResult<PublicTemplateMetadata[]>.Failure("unavailable");
            using JsonDocument json = JsonDocument.Parse(buffer.AsMemory(0, length), new JsonDocumentOptions { MaxDepth = 16 });
            if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("templates", out JsonElement entries) ||
                entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() > MaxTemplateCount)
                return PublicReadResult<PublicTemplateMetadata[]>.Failure("unavailable");
            List<PublicTemplateMetadata> result = new List<PublicTemplateMetadata>();
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement entry in entries.EnumerateArray())
            {
                ct.ThrowIfCancellationRequested();
                if (!ReadText(entry, "key", 60, out string key) || !Slug.IsValid(key) || !keys.Add(key) ||
                    !ReadText(entry, "displayName", 128, out string name) || !ReadText(entry, "description", 512, out string description) ||
                    !ReadText(entry, "agentType", 64, out string type) || !ReadText(entry, "version", 32, out string version))
                    return PublicReadResult<PublicTemplateMetadata[]>.Failure("unavailable");
                result.Add(new(key, name, description, type, version, new Uri(origin.Value, $"/templates/{key}.html").AbsoluteUri));
            }
            return PublicReadResult<PublicTemplateMetadata[]>.Retrieved(result.OrderBy(t => t.Key, StringComparer.Ordinal).ToArray());
        }
        catch (Exception ex) when (ex is JsonException or IOException or PublicReadUnavailableException)
        {
            ct.ThrowIfCancellationRequested();
            return PublicReadResult<PublicTemplateMetadata[]>.Failure("unavailable");
        }
    }

    private static bool ReadText(JsonElement entry, string name, int max, out string value)
    {
        value = "";
        if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty(name, out JsonElement field) || field.ValueKind != JsonValueKind.String) return false;
        value = field.GetString() ?? "";
        return value.Length <= max && !string.IsNullOrWhiteSpace(value);
    }

    private static bool IsPublic(PublicSiteCandidate candidate) => candidate.IsPublished && Slug.IsValid(candidate.Slug);
    private PublicSiteMetadata Project(PublicSiteCandidate candidate) => new(candidate.Slug, Bound(candidate.Title, 512),
        candidate.Description is null ? null : Bound(candidate.Description, 2048),
        new Uri(origin.Value, $"/public/{candidate.Slug}/").AbsoluteUri, DateTime.SpecifyKind(candidate.UpdatedUtc, DateTimeKind.Utc));

    private static string Bound(string value, int max) => value.Length <= max ? value : value[..(char.IsHighSurrogate(value[max - 1]) ? max - 1 : max)];
}
