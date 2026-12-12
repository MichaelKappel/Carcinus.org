namespace Carcinus.Application.DTOs;

public sealed record KnowledgeBaseDto(
    Guid KnowledgeBaseId,
    Guid PersonaId,
    string Title,
    string? Description,
    Int32 DocumentCount,
    Int32 ChunkCount,
    DateTime DateCreatedUtc,
    DateTime DateModifiedUtc
);

public sealed record KnowledgeDocumentDto(
    Guid DocumentId,
    string Title,
    string SourceType,
    string? SourceUrl,
    string? OriginalFileName,
    Int32 ChunkCount,
    DateTime DateCreatedUtc
);

public sealed record KnowledgeQueryRequest(
    string Query,
    Int32 MaxResults = 10,
    string[]? Tags = null,
    Boolean IncludeInactive = false
);

public sealed record KnowledgeQueryResponse(
    string Query,
    List<KnowledgeQueryResult> Results
);

public sealed record KnowledgeQueryResult(
    Guid DocumentId,
    Guid ChunkId,
    string Title,
    string Snippet,
    Double Score,
    string? SourceUrl,
    Dictionary<string, string>? Metadata
);

public sealed record IngestDocumentRequest(
    string Title,
    string Content,
    string SourceType = "text",
    string? SourceUrl = null,
    string? OriginalFileName = null,
    string[]? Tags = null
);
