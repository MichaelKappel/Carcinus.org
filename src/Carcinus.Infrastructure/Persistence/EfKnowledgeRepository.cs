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

    public async Task<KnowledgeBase?> GetByPersonaIdAsync(Guid personaId, CancellationToken ct = default) =>
        await _db.KnowledgeBases.FirstOrDefaultAsync(k => k.PersonaId == personaId && k.IsActive, ct);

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

    public async Task<KnowledgeDocument?> GetDocumentByIdAsync(Guid documentId, CancellationToken ct = default) =>
        await _db.KnowledgeDocuments.Include(d => d.Chunks).Include(d => d.Tags)
            .FirstOrDefaultAsync(d => d.DocumentId == documentId, ct);

    public async Task<List<KnowledgeDocument>> GetDocumentsByBaseIdAsync(Guid knowledgeBaseId, CancellationToken ct = default) =>
        await _db.KnowledgeDocuments.Where(d => d.KnowledgeBaseId == knowledgeBaseId && d.IsActive)
            .OrderByDescending(d => d.DateCreatedUtc).ToListAsync(ct);

    public async Task AddDocumentAsync(KnowledgeDocument document, CancellationToken ct = default)
    {
        _db.KnowledgeDocuments.Add(document);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddChunkAsync(KnowledgeChunk chunk, CancellationToken ct = default)
    {
        _db.KnowledgeChunks.Add(chunk);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default)
    {
        _db.KnowledgeChunks.AddRange(chunks);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<KnowledgeChunk>> SearchChunksAsync(Guid knowledgeBaseId, string query, Int32 maxResults, Boolean includeInactive, CancellationToken ct = default)
    {
        IQueryable<KnowledgeChunk> chunks = _db.KnowledgeChunks
            .Where(c => _db.KnowledgeDocuments
                .Where(d => d.KnowledgeBaseId == knowledgeBaseId && (includeInactive || d.IsActive))
                .Select(d => d.DocumentId)
                .Contains(c.DocumentId));

        if (!string.IsNullOrWhiteSpace(query))
        {
            string lowerQuery = query.ToLowerInvariant();
            chunks = chunks.Where(c => c.ChunkText.ToLower().Contains(lowerQuery));
        }

        return await chunks.OrderBy(c => c.ChunkText.Length)
            .Take(maxResults)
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
            .Where(d => d.KnowledgeBaseId == knowledgeBaseId)
            .Select(d => d.DocumentId)
            .Contains(c.DocumentId));

        if (!string.IsNullOrWhiteSpace(query))
        {
            string lowerQuery = query.ToLowerInvariant();
            chunks = chunks.Where(c => c.ChunkText.ToLower().Contains(lowerQuery));
        }

        return await chunks.OrderBy(c => c.ChunkText.Length)
            .Take(maxResults)
            .ToListAsync(ct);
    }
}
