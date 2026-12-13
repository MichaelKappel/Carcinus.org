namespace Carcinus.Application.DTOs;

public sealed record KnowledgeBaseDto(Guid KnowledgeBaseId, Guid PersonaId, string Title, string? Description, int DocumentCount, int ChunkCount, DateTime DateCreatedUtc, DateTime DateModifiedUtc);
public sealed record KnowledgeDocumentDto(Guid DocumentId, string Title, string SourceType, string? SourceUrl, string? OriginalFileName, int ChunkCount, DateTime DateCreatedUtc, string? ContentHash = null, string Authority = "untrusted_private_evidence");
public sealed record KnowledgeQueryRequest(string Query, int MaxResults = 10, string[]? Tags = null, bool IncludeInactive = false);
public sealed record KnowledgeQueryResponse(string Query, List<KnowledgeQueryResult> Results);
public sealed record KnowledgeQueryResult(Guid DocumentId, Guid ChunkId, string Title, string Snippet, double Score, string? SourceUrl, Dictionary<string, string>? Metadata, int ChunkIndex = 0, string? ContentHash = null);
public sealed record IngestDocumentRequest(string Title, string Content, string SourceType = "text", string? SourceUrl = null, string? OriginalFileName = null, string[]? Tags = null, Guid? DocumentId = null);
public sealed record KnowledgeDocumentPage(KnowledgeDocumentDto[] Documents, int? NextOffset, bool Truncated);
public sealed record KnowledgeArtifact(KnowledgeDocumentDto Document, string Content, string Integrity, string Authority);
