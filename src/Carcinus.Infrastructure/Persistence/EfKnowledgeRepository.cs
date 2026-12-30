using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfKnowledgeRepository : IKnowledgeRepository
{
    private readonly PersonaDbContext _db;

    public EfKnowledgeRepository(PersonaDbContext db) => _db = db;

    public async Task<KnowledgeBase?> GetByPersonaIdAsync(Guid personaId, CancellationToken ct = default)
    {
        List<KnowledgeBase> matches = await _db.KnowledgeBases.Where(k => k.PersonaId == personaId && k.IsActive).Take(2).ToListAsync(ct);
        if (matches.Count > 1) throw new ConflictException("ambiguous_knowledge_base");
        return matches.SingleOrDefault();
    }

    public async Task AddAsync(KnowledgeBase knowledgeBase, CancellationToken ct = default)
    {
        _db.KnowledgeBases.Add(knowledgeBase);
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

    public Task<List<KnowledgeChunk>> SearchChunksAsync(Guid knowledgeBaseId, string query, string[] tags, int maxResults, CancellationToken ct = default)
    {
        IQueryable<KnowledgeDocument> documents = _db.KnowledgeDocuments.Where(d => d.KnowledgeBaseId == knowledgeBaseId && d.KnowledgeBase!.IsActive && d.IsActive);
        if (tags.Length > 0) documents = documents.Where(d => _db.KnowledgeTags.Any(t => t.DocumentId == d.DocumentId && tags.Contains(t.Tag)));
        IQueryable<KnowledgeChunk> chunks = _db.KnowledgeChunks.Where(c => c.ChunkText.Length <= 2048 && documents.Select(d => d.DocumentId).Contains(c.DocumentId));
        if (!string.IsNullOrWhiteSpace(query))
        {
            string text = query.ToLowerInvariant();
#pragma warning disable CA1304, CA1311 // This runs in the database, as LOWER.
            chunks = chunks.Where(c => c.ChunkText.ToLower().Contains(text));
#pragma warning restore CA1304, CA1311
        }
        return chunks.AsNoTracking().Include(c => c.Document).OrderBy(c => c.ChunkText.Length).ThenBy(c => c.DocumentId).ThenBy(c => c.ChunkIndex).ThenBy(c => c.ChunkId).Take(Math.Clamp(maxResults, 1, 50)).ToListAsync(ct);
    }
}
