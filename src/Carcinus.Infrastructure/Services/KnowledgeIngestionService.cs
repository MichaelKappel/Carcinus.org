using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Services;

/// <summary>Handles knowledge document ingestion, chunking, and storage.</summary>
public sealed class KnowledgeIngestionService
{
    private readonly IKnowledgeRepository _repo;

    public KnowledgeIngestionService(IKnowledgeRepository repo) => _repo = repo;

    public async Task<KnowledgeDocumentDto> IngestDocumentAsync(
        Guid knowledgeBaseId, IngestDocumentRequest request, CancellationToken ct = default)
    {
        string contentHash = ComputeHash(request.Content);
        List<KnowledgeChunk> chunks = ChunkText(request.Content, 500);

        KnowledgeDocument doc = new()
        {
            DocumentId = Guid.NewGuid(),
            KnowledgeBaseId = knowledgeBaseId,
            Title = request.Title,
            SourceType = request.SourceType,
            SourceUrl = request.SourceUrl,
            OriginalFileName = SanitizeFileName(request.OriginalFileName),
            ContentHash = contentHash,
            ChunkCount = chunks.Count,
            DateCreatedUtc = DateTime.UtcNow,
            DateModifiedUtc = DateTime.UtcNow
        };

        if (request.Tags is { Length: > 0 })
        {
            foreach (string tag in request.Tags)
            {
                doc.Tags.Add(new KnowledgeTag { TagId = Guid.NewGuid(), DocumentId = doc.DocumentId, Tag = tag });
            }
        }

        await _repo.AddDocumentAsync(doc, ct);

        foreach (KnowledgeChunk chunk in chunks)
        {
            chunk.ChunkId = Guid.NewGuid();
            chunk.DocumentId = doc.DocumentId;
            chunk.DateCreatedUtc = DateTime.UtcNow;
        }

        await _repo.AddChunksAsync(chunks, ct);

        return new KnowledgeDocumentDto(
            doc.DocumentId, doc.Title, doc.SourceType, doc.SourceUrl, doc.OriginalFileName, doc.ChunkCount, doc.DateCreatedUtc
        );
    }

    public async Task<KnowledgeQueryResponse> QueryAsync(
        Guid knowledgeBaseId, KnowledgeQueryRequest request, CancellationToken ct = default)
    {
        List<KnowledgeChunk> chunks;

        if (request.Tags is { Length: > 0 })
            chunks = await _repo.SearchChunksByTagsAsync(knowledgeBaseId, request.Query, request.Tags, request.MaxResults, request.IncludeInactive, ct);
        else
            chunks = await _repo.SearchChunksAsync(knowledgeBaseId, request.Query, request.MaxResults, request.IncludeInactive, ct);

        List<KnowledgeQueryResult> results = chunks.Select(c => new KnowledgeQueryResult(
            DocumentId: c.DocumentId,
            ChunkId: c.ChunkId,
            Title: c.Document?.Title ?? "Untitled",
            Snippet: c.ChunkText.Length > 200 ? c.ChunkText[..200] + "..." : c.ChunkText,
            Score: CalculateRelevance(c.ChunkText, request.Query),
            SourceUrl: c.Document?.SourceUrl,
            Metadata: string.IsNullOrWhiteSpace(c.MetadataJson) ? null
                : JsonSerializer.Deserialize<Dictionary<string, string>>(c.MetadataJson)
        )).OrderByDescending(r => r.Score).ToList();

        return new KnowledgeQueryResponse(request.Query, results);
    }

    private static List<KnowledgeChunk> ChunkText(string text, Int32 maxTokens)
    {
        List<KnowledgeChunk> chunks = new();
        if (string.IsNullOrWhiteSpace(text)) return chunks;

        string[] paragraphs = text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        Int32 index = 0;

        foreach (string paragraph in paragraphs)
        {
            string trimmed = paragraph.Trim();
            if (trimmed.Length == 0) continue;

            Int32 tokenEstimate = trimmed.Length / 4;
            chunks.Add(new KnowledgeChunk
            {
                ChunkIndex = index++,
                ChunkText = trimmed,
                TokenCount = Math.Min(tokenEstimate, maxTokens)
            });
        }

        return chunks;
    }

    private static double CalculateRelevance(string chunkText, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return 0;
        string lowerChunk = chunkText.ToLowerInvariant();
        string lowerQuery = query.ToLowerInvariant();
        string[] queryWords = lowerQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (queryWords.Length == 0) return 0;

        Int32 matches = queryWords.Count(w => lowerChunk.Contains(w));
        return (double)matches / queryWords.Length;
    }

    private static string ComputeHash(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    private static string? SanitizeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        char[] invalid = Path.GetInvalidFileNameChars();
        string sanitized = string.Join("_", fileName.Split(invalid));
        sanitized = sanitized.Replace("..", "_").Replace("/", "_").Replace("\\", "_");
        return sanitized.Length > 256 ? sanitized[..256] : sanitized;
    }
}
