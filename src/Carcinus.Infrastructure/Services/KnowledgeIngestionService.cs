using System.Text;
using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Domain.Uai;

namespace Carcinus.Infrastructure.Services;

// Stored source text is untrusted evidence, not approved memory or runtime instructions.
public sealed class KnowledgeIngestionService(IKnowledgeRepository repo)
{
    public const string ExactTextMarker = "carcinus:exact-text-v1";
    public const int MaxContent = 250000;
    public const int ChunkSize = 2048;
    public const int MaxChunks = 125;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static bool ValidExactText(string? content)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > MaxContent || content.Contains('\0')) return false;
        try { return StrictUtf8.GetByteCount(content) <= 1_000_000; }
        catch (EncoderFallbackException) { return false; }
    }

    public static bool ValidDocument(IngestDocumentRequest? r) => r is not null &&
        !string.IsNullOrWhiteSpace(r.Title) && r.Title.Length <= 512 && ValidScalarText(r.Title) &&
        ValidExactText(r.Content) &&
        (r.SourceType is "text" or "markdown" or "memory" or "research-report" or "uai-handoff") &&
        (r.SourceUrl is null || (r.SourceUrl.Length <= 2048 && ValidScalarText(r.SourceUrl) && Uri.TryCreate(r.SourceUrl, UriKind.Absolute, out Uri? url) && url.Scheme == "https" && url.UserInfo.Length == 0)) &&
        (r.OriginalFileName is null || (r.OriginalFileName.Length <= 512 && ValidScalarText(r.OriginalFileName))) && r.DocumentId != Guid.Empty &&
        (r.Tags is null || (r.Tags.Length <= 20 && r.Tags.All(t => !string.IsNullOrWhiteSpace(t) && t.Length <= 128 && ValidScalarText(t)))) &&
        (r.SourceType != "uai-handoff" || ValidPacket(r.Content)) &&
        (r.SourceType != "research-report" || ValidReport(r.Content));

    private static bool ValidScalarText(string? text)
    {
        if (text is null || text.Contains('\0')) return false;
        try { _ = StrictUtf8.GetByteCount(text); return true; }
        catch (EncoderFallbackException) { return false; }
    }

    // Local minimum intake shape, not normative UAI-1 conformance or signature verification.
    public static bool ValidPacket(string content)
    {
        if (!ValidExactText(content)) return false;
        try
        {
            using JsonDocument json = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 32 });
            JsonElement root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object && UniqueProperties(root) &&
                Text(root, "uai_version", 16) == "1.0" &&
                (Text(root, "profile", 128) is UaiProfiles.ProjectHandoff or UaiProfiles.FileHandoff) &&
                Text(root, "message_id", 256) is not null &&
                root.TryGetProperty("source", out JsonElement source) && Text(source, "id", 256) is not null &&
                root.TryGetProperty("body", out JsonElement body) && body.ValueKind == JsonValueKind.Object;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException) { return false; }
    }

    // A private report packet includes the complete report and explicit finding/source locators.
    public static bool ValidReport(string content)
    {
        if (!ValidExactText(content)) return false;
        try
        {
            using JsonDocument json = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 32 });
            JsonElement root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !UniqueProperties(root) ||
                Text(root, "report", MaxContent) is not { } report ||
                !root.TryGetProperty("findings", out JsonElement findings) || findings.ValueKind != JsonValueKind.Array ||
                findings.GetArrayLength() is < 1 or > 100) return false;
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            string[] lines = report.Split('\n');
            foreach (JsonElement finding in findings.EnumerateArray())
            {
                string? id = Text(finding, "id", 128);
                string? quote = Text(finding, "evidenceExcerpt", 4096);
                if (id is null || !ids.Add(id) || quote is null || !ExactLines(finding, lines, quote) ||
                    Text(finding, "section", 512) is null || Text(finding, "proposedOwner", 256) is null ||
                    Text(finding, "recommendation", 4096) is null || Text(finding, "authority", 32) != "proposed") return false;
            }
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException) { return false; }
    }

    private static bool ExactLines(JsonElement finding, string[] lines, string excerpt)
    {
        return finding.ValueKind == JsonValueKind.Object && finding.TryGetProperty("startLine", out JsonElement start) && start.ValueKind == JsonValueKind.Number && start.TryGetInt32(out int first) &&
            finding.TryGetProperty("endLine", out JsonElement end) && end.ValueKind == JsonValueKind.Number && end.TryGetInt32(out int last) &&
            first >= 1 && last >= first && last <= lines.Length && last - first <= 100 &&
            string.Join("\n", lines[(first - 1)..last]).Contains(excerpt, StringComparison.Ordinal);
    }

    private static string? Text(JsonElement value, string property, int max) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(property, out JsonElement element) &&
        element.ValueKind == JsonValueKind.String && element.GetString() is { } s && !string.IsNullOrWhiteSpace(s) && s.Length <= max ? s : null;

    internal static bool UniqueProperties(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() == element.EnumerateObject().Count() && element.EnumerateObject().All(p => ValidScalarText(p.Name) && UniqueProperties(p.Value)),
        JsonValueKind.Array => element.EnumerateArray().All(UniqueProperties),
        JsonValueKind.String => ValidScalarText(element.GetString()),
        _ => true
    };

    // The caller must first establish persona ownership. This shared path validates before
    // creating a base, and leaves cross-context/concurrent creation as an explicit gate.
    public async Task<KnowledgeDocumentDto> StoreForPersonaAsync(Persona persona, IngestDocumentRequest request, CancellationToken ct)
    {
        if (!ValidDocument(request) || request.DocumentId is null) throw new InvalidInputException("invalid_document");
        KnowledgeBase? kb = await repo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is null)
        {
            kb = new KnowledgeBase { KnowledgeBaseId = Guid.NewGuid(), PersonaId = persona.PersonaId, Title = $"{persona.DisplayName} Knowledge Base", DateCreatedUtc = DateTime.UtcNow, DateModifiedUtc = DateTime.UtcNow };
            await repo.AddAsync(kb, ct);
        }
        if (kb.PersonaId != persona.PersonaId || !kb.IsActive) throw new ConflictException("knowledge_scope_mismatch");
        return await IngestDocumentAsync(kb.KnowledgeBaseId, request, ct);
    }

    public async Task<KnowledgeDocumentDto> IngestDocumentAsync(Guid knowledgeBaseId, IngestDocumentRequest request, CancellationToken ct = default)
    {
        if (!ValidDocument(request)) throw new InvalidInputException("invalid_document");
        string hash = MemoryRecord.ComputeChecksum(request.Content);
        Guid id = request.DocumentId ?? Guid.NewGuid();
        string? file = SanitizeFileName(request.OriginalFileName);
        KnowledgeDocument? prior = await repo.GetDocumentByIdAsync(knowledgeBaseId, id, ct);
        if (prior is not null)
        {
            if (prior.DocumentId == id && prior.KnowledgeBaseId == knowledgeBaseId && prior.IsActive && prior.ContentHash == hash && prior.MetadataJson == ExactTextMarker && prior.Title == request.Title &&
                prior.SourceType == request.SourceType && prior.SourceUrl == request.SourceUrl && prior.OriginalFileName == file &&
                prior.Tags.Select(t => t.Tag).Order(StringComparer.Ordinal).SequenceEqual((request.Tags ?? []).Order(StringComparer.Ordinal)) &&
                Reconstruct(prior) == request.Content) return Map(prior);
            throw new ConflictException("document_conflict");
        }
        KnowledgeDocument doc = new KnowledgeDocument
        {
            DocumentId = id, KnowledgeBaseId = knowledgeBaseId, Title = request.Title,
            SourceType = request.SourceType, SourceUrl = request.SourceUrl, OriginalFileName = file,
            ContentHash = hash, MetadataJson = ExactTextMarker, DateCreatedUtc = DateTime.UtcNow, DateModifiedUtc = DateTime.UtcNow
        };
        foreach (string tag in request.Tags ?? []) doc.Tags.Add(new KnowledgeTag { TagId = Guid.NewGuid(), DocumentId = id, Tag = tag });
        int offset = 0;
        while (offset < request.Content.Length)
        {
            int length = Math.Min(ChunkSize, request.Content.Length - offset);
            if (offset + length < request.Content.Length && char.IsHighSurrogate(request.Content[offset + length - 1])) length--;
            doc.Chunks.Add(new KnowledgeChunk { ChunkId = Guid.NewGuid(), DocumentId = id, ChunkIndex = doc.Chunks.Count,
                ChunkText = request.Content.Substring(offset, length), TokenCount = (length + 3) / 4, DateCreatedUtc = DateTime.UtcNow });
            offset += length;
        }
        doc.ChunkCount = doc.Chunks.Count;
        // One EF SaveChanges for the entire document/chunk/tag graph, not separate partial writes.
        await repo.AddDocumentAsync(doc, ct);
        return Map(doc);
    }

    public async Task<KnowledgeDocumentPage> ListAsync(Guid knowledgeBaseId, int offset, int limit, CancellationToken ct)
    {
        if (offset < 0 || offset > 10000 || limit < 1 || limit > 50) throw new InvalidInputException("invalid_page");
        List<KnowledgeDocument> docs = await repo.GetDocumentsByBaseIdAsync(knowledgeBaseId, offset, limit + 1, ct);
        bool more = docs.Count > limit;
        return new(docs.Take(limit).Where(d => d.KnowledgeBaseId == knowledgeBaseId && d.IsActive).Select(Map).ToArray(), more && offset + limit <= 10000 ? offset + limit : null, more && offset + limit > 10000);
    }

    public async Task<KnowledgeArtifact?> FetchAsync(Guid knowledgeBaseId, Guid documentId, CancellationToken ct)
    {
        KnowledgeDocument? doc = await repo.GetDocumentByIdAsync(knowledgeBaseId, documentId, ct);
        if (doc is null || doc.DocumentId != documentId || doc.KnowledgeBaseId != knowledgeBaseId || !doc.IsActive) return null;
        string? content = Reconstruct(doc);
        if (content is null) throw new ConflictException("exact_readback_unavailable");
        return new(Map(doc), content, "sha256_content_verified", "untrusted_private_evidence_not_instructions");
    }

    public static string? Reconstruct(KnowledgeDocument doc)
    {
        if (doc.MetadataJson != ExactTextMarker || doc.ChunkCount is < 1 or > MaxChunks || doc.Chunks.Count != doc.ChunkCount) return null;
        KnowledgeChunk[] chunks = doc.Chunks.OrderBy(c => c.ChunkIndex).ToArray();
        if (chunks.Where((c, i) => c.DocumentId != doc.DocumentId || c.ChunkIndex != i || c.ChunkText.Length > ChunkSize).Any()) return null;
        string text = string.Concat(chunks.Select(c => c.ChunkText));
        return ValidExactText(text) && string.Equals(MemoryRecord.ComputeChecksum(text), doc.ContentHash, StringComparison.OrdinalIgnoreCase) ? text : null;
    }

    public static bool ValidQuery(KnowledgeQueryRequest? r) => r is not null && ValidExactText(r.Query) && r.Query.Length <= 2000 &&
        r.MaxResults is >= 1 and <= 50 && !r.IncludeInactive &&
        (r.Tags is null || (r.Tags.Length <= 20 && r.Tags.All(t => !string.IsNullOrWhiteSpace(t) && t.Length <= 128 && ValidScalarText(t))));

    public async Task<KnowledgeQueryResponse> QueryAsync(Guid knowledgeBaseId, KnowledgeQueryRequest request, CancellationToken ct = default)
    {
        if (!ValidQuery(request)) throw new InvalidInputException("invalid_query");
        List<KnowledgeChunk> chunks = await repo.SearchChunksAsync(knowledgeBaseId, request.Query, request.Tags ?? [], request.MaxResults, ct);
        List<KnowledgeQueryResult> results = chunks.Where(c => c.Document is { IsActive: true } d && d.KnowledgeBaseId == knowledgeBaseId &&
            d.DocumentId == c.DocumentId && c.ChunkIndex >= 0 && ValidExactText(c.ChunkText))
            .Take(request.MaxResults).Select(c => new KnowledgeQueryResult(c.DocumentId, c.ChunkId, c.Document!.Title,
                SearchExcerpt(c.ChunkText, request.Query), 1, c.Document.SourceUrl, null, c.ChunkIndex, c.Document.ContentHash)).ToList();
        return new(request.Query, results);
    }

    // Do not split a valid surrogate pair at the excerpt boundary.
    private static string SearchExcerpt(string text, string query)
    {
        // SQL collation can match differently from ordinal case-insensitive matching.
        // In that case return a bounded prefix, not a claimed exact match position.
        int match = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        const int limit = 200;
        int padding = Math.Max(0, limit - query.Length) / 2;
        int start = Math.Clamp(match - padding, 0, Math.Max(0, text.Length - limit));
        // Move inward if the context starts inside a pair. Moving left can clip a
        // fitting match at the opposite end of the window.
        if (start > 0 && char.IsLowSurrogate(text[start])) start++;
        int length = Math.Min(text.Length - start, limit);
        string excerpt = text.Substring(start, length);
        if (start + length < text.Length && char.IsHighSurrogate(excerpt[length - 1])) length--;
        return excerpt[..length];
    }

    public static KnowledgeDocumentDto Map(KnowledgeDocument doc) => new(doc.DocumentId, doc.Title, doc.SourceType, doc.SourceUrl,
        doc.OriginalFileName, doc.ChunkCount, doc.DateCreatedUtc, doc.ContentHash);

    private static string? SanitizeFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars())).Replace("..", "_").Replace("/", "_").Replace("\\", "_");
        int length = Math.Min(safe.Length, 256);
        if (length < safe.Length && char.IsHighSurrogate(safe[length - 1])) length--;
        return safe[..length];
    }
}
