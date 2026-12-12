namespace Carcinus.Domain.Entities;

/// <summary>A knowledge base attached to a persona for RAG-style retrieval.</summary>
public sealed class KnowledgeBase
{
    public Guid KnowledgeBaseId { get; set; }
    public Guid PersonaId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DateCreatedUtc { get; set; }
    public DateTime DateModifiedUtc { get; set; }
    public Boolean IsActive { get; set; } = true;
    public ICollection<KnowledgeDocument> Documents { get; set; } = new List<KnowledgeDocument>();
}

/// <summary>A document uploaded or ingested into a knowledge base.</summary>
public sealed class KnowledgeDocument
{
    public Guid DocumentId { get; set; }
    public Guid KnowledgeBaseId { get; set; }
    public KnowledgeBase? KnowledgeBase { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public string? OriginalFileName { get; set; }
    public string? ContentHash { get; set; }
    public Int32 ChunkCount { get; set; }
    public string? MetadataJson { get; set; }
    public DateTime DateCreatedUtc { get; set; }
    public DateTime DateModifiedUtc { get; set; }
    public Boolean IsActive { get; set; } = true;
    public ICollection<KnowledgeChunk> Chunks { get; set; } = new List<KnowledgeChunk>();
    public ICollection<KnowledgeTag> Tags { get; set; } = new List<KnowledgeTag>();
}

/// <summary>A text chunk from a knowledge document for retrieval.</summary>
public sealed class KnowledgeChunk
{
    public Guid ChunkId { get; set; }
    public Guid DocumentId { get; set; }
    public KnowledgeDocument? Document { get; set; }
    public string ChunkText { get; set; } = string.Empty;
    public Int32 ChunkIndex { get; set; }
    public Int32 TokenCount { get; set; }
    public string? EmbeddingJson { get; set; }
    public string? MetadataJson { get; set; }
    public DateTime DateCreatedUtc { get; set; }
}

/// <summary>A tag/label for categorizing knowledge documents.</summary>
public sealed class KnowledgeTag
{
    public Guid TagId { get; set; }
    public Guid DocumentId { get; set; }
    public KnowledgeDocument? Document { get; set; }
    public string Tag { get; set; } = string.Empty;
}
