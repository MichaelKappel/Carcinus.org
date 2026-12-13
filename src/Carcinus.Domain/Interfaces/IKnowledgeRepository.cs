using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IKnowledgeRepository
{
    Task<KnowledgeBase?> GetByIdAsync(Guid knowledgeBaseId, CancellationToken ct = default);
    Task<KnowledgeBase?> GetByPersonaIdAsync(Guid personaId, CancellationToken ct = default);
    Task AddAsync(KnowledgeBase knowledgeBase, CancellationToken ct = default);
    Task UpdateAsync(KnowledgeBase knowledgeBase, CancellationToken ct = default);

    Task<KnowledgeDocument?> GetDocumentByIdAsync(Guid knowledgeBaseId, Guid documentId, CancellationToken ct = default);
    Task<List<KnowledgeDocument>> GetDocumentsByBaseIdAsync(Guid knowledgeBaseId, int offset, int count, CancellationToken ct = default);
    Task AddDocumentAsync(KnowledgeDocument document, CancellationToken ct = default);

    Task<List<KnowledgeChunk>> SearchChunksAsync(Guid knowledgeBaseId, string query, Int32 maxResults, Boolean includeInactive, CancellationToken ct = default);
    Task<List<KnowledgeChunk>> SearchChunksByTagsAsync(Guid knowledgeBaseId, string query, string[] tags, Int32 maxResults, Boolean includeInactive, CancellationToken ct = default);
}
