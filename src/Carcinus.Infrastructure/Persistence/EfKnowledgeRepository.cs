using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfKnowledgeRepository : IKnowledgeRepository
{
    private readonly PersonaDbContext _db;

    public EfKnowledgeRepository(PersonaDbContext db) => _db = db;

    public async Task<KnowledgeBase?> GetByIdAsync(Guid knowledgeBaseId, CancellationToken ct = default) =>
        await _db.KnowledgeBases.FirstOrDefaultAsync(k => k.KnowledgeBaseId == knowledgeBaseId, ct);

    public async Task<KnowledgeBase?> GetByPersonaIdAsync(Guid personaId, CancellationToken ct = default)
    {
        var matches = await _db.KnowledgeBases.Where(k => k.PersonaId == personaId && k.IsActive).Take(2).ToListAsync(ct);
        if (matches.Count > 1) throw new InvalidOperationException("ambiguous_knowledge_base");
        return matches.SingleOrDefault();
    }

    public async Task AddAsync(KnowledgeBase knowledgeBase, CancellationToken ct = default)
    {
        _db.KnowledgeBases.Add(knowledgeBase);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(KnowledgeBase knowledgeBase, CancellationToken ct = default)
    {
        _db.KnowledgeBases.Update(knowledgeBase);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<KnowledgeDocument?> GetDocumentByIdAsync(Guid knowledgeBaseId, Guid documentId, CancellationToken ct = default) =>
        await _db.KnowledgeDocuments.AsNoTracking().Include(d => d.Chunks.Where(c => c.ChunkText.Length <= 2048).OrderBy(c => c.ChunkIndex).Take(127)).Include(d => d.Tags.Take(21))
            .FirstOrDefaultAsync(d => d.KnowledgeBaseId == knowledgeBaseId && d.DocumentId == documentId && d.IsActive && d.KnowledgeBase!.IsActive, ct);

    public async Task<List<KnowledgeDocument>> GetDocumentsByBaseIdAsync(Guid knowledgeBaseId, int offset, int count, CancellationToken ct = default) =>
        await _db.KnowledgeDocuments.AsNoTracking().Where(d => d.KnowledgeBaseId == knowledgeBaseId && d.IsActive && d.KnowledgeBase!.IsActive)
            .OrderByDescending(d => d.DateCreatedUtc).ThenBy(d => d.DocumentId).Skip(Math.Clamp(offset, 0, 10000)).Take(Math.Clamp(count, 1, 51)).ToListAsync(ct);

    public async Task AddDocumentAsync(KnowledgeDocument document, CancellationToken ct = default)
    {
        _db.KnowledgeDocuments.Add(document);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<KnowledgeChunk>> SearchChunksAsync(Guid knowledgeBaseId, string query, Int32 maxResults, Boolean includeInactive, CancellationToken ct = default)
    {
        IQueryable<KnowledgeChunk> chunks = _db.KnowledgeChunks
            .Where(c => _db.KnowledgeDocuments
                .Where(d => d.KnowledgeBaseId == knowledgeBaseId && d.KnowledgeBase!.IsActive && (includeInactive || d.IsActive))
                .Select(d => d.DocumentId)
                .Contains(c.DocumentId));

        if (!string.IsNullOrWhiteSpace(query))
        {
            string lowerQuery = query.ToLowerInvariant();
            chunks = chunks.Where(c => c.ChunkText.ToLower().Contains(lowerQuery));
        }

        return await chunks.Where(c => c.ChunkText.Length <= 2048).AsNoTracking().Include(c => c.Document).OrderBy(c => c.ChunkText.Length).ThenBy(c => c.DocumentId).ThenBy(c => c.ChunkIndex).ThenBy(c => c.ChunkId)
            .Take(Math.Clamp(maxResults, 1, 50))
            .ToListAsync(ct);
    }

    public async Task<List<KnowledgeChunk>> SearchChunksByTagsAsync(Guid knowledgeBaseId, string query, string[] tags, Int32 maxResults, Boolean includeInactive, CancellationToken ct = default)
    {
        IQueryable<Guid> taggedDocIds = _db.KnowledgeTags
            .Where(t => tags.Contains(t.Tag))
            .Select(t => t.DocumentId)
            .Distinct();

        IQueryable<KnowledgeChunk> chunks = _db.KnowledgeChunks
            .Where(c => taggedDocIds.Contains(c.DocumentId));

        if (!includeInactive)
            chunks = chunks.Where(c => _db.KnowledgeDocuments
                .Where(d => d.DocumentId == c.DocumentId && d.IsActive).Any());

        chunks = chunks.Where(c => _db.KnowledgeDocuments
            .Where(d => d.KnowledgeBaseId == knowledgeBaseId && d.KnowledgeBase!.IsActive)
            .Select(d => d.DocumentId)
            .Contains(c.DocumentId));

        if (!string.IsNullOrWhiteSpace(query))
        {
            string lowerQuery = query.ToLowerInvariant();
            chunks = chunks.Where(c => c.ChunkText.ToLower().Contains(lowerQuery));
        }

        return await chunks.Where(c => c.ChunkText.Length <= 2048).AsNoTracking().Include(c => c.Document).OrderBy(c => c.ChunkText.Length).ThenBy(c => c.DocumentId).ThenBy(c => c.ChunkIndex).ThenBy(c => c.ChunkId)
            .Take(Math.Clamp(maxResults, 1, 50))
            .ToListAsync(ct);
    }
}
