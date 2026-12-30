using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IKnowledgeRepository
{
    Task<KnowledgeBase?> GetByPersonaIdAsync(Guid personaId, CancellationToken ct = default);
    Task AddAsync(KnowledgeBase knowledgeBase, CancellationToken ct = default);

    Task<KnowledgeDocument?> GetDocumentByIdAsync(Guid knowledgeBaseId, Guid documentId, CancellationToken ct = default);
    Task<List<KnowledgeDocument>> GetDocumentsByBaseIdAsync(Guid knowledgeBaseId, int offset, int count, CancellationToken ct = default);
    Task AddDocumentAsync(KnowledgeDocument document, CancellationToken ct = default);

    /// <summary>Parts of active documents that contain the text, the shortest first. Without tags, documents of any tag count.</summary>
    Task<List<KnowledgeChunk>> SearchChunksAsync(Guid knowledgeBaseId, string query, string[] tags, int maxResults, CancellationToken ct = default);
}
