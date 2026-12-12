using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[Route("v2/personas/{slug}/knowledge")]
public sealed class KnowledgeController : ControllerBase
{
    private readonly IKnowledgeRepository _knowledgeRepo;
    private readonly KnowledgeIngestionService _ingestion;
    private readonly IPersonaRepository _personaRepo;

    public KnowledgeController(
        IKnowledgeRepository knowledgeRepo,
        KnowledgeIngestionService ingestion,
        IPersonaRepository personaRepo)
    {
        _knowledgeRepo = knowledgeRepo;
        _ingestion = ingestion;
        _personaRepo = personaRepo;
    }

    [HttpGet("manifest")]
    public async Task<IActionResult> GetManifest(string slug, CancellationToken ct)
    {
        Persona? persona = await _personaRepo.GetBySlugAsync(slug, ct);
        if (persona is null) return NotFound(new { error = "Persona not found" });

        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is null) return Ok(new { knowledgeBaseExists = false });

        List<KnowledgeDocument> docs = await _knowledgeRepo.GetDocumentsByBaseIdAsync(kb.KnowledgeBaseId, ct);
        List<KnowledgeChunk> chunks = await _knowledgeRepo.SearchChunksAsync(kb.KnowledgeBaseId, "", 1000, true, ct);

        return Ok(new
        {
            knowledgeBaseId = kb.KnowledgeBaseId,
            title = kb.Title,
            description = kb.Description,
            documentCount = docs.Count,
            chunkCount = chunks.Count,
            documents = docs.Select(d => new
            {
                documentId = d.DocumentId,
                title = d.Title,
                sourceType = d.SourceType,
                sourceUrl = d.SourceUrl,
                originalFileName = d.OriginalFileName,
                chunkCount = d.ChunkCount,
                dateCreatedUtc = d.DateCreatedUtc
            }),
            dateCreatedUtc = kb.DateCreatedUtc,
            dateModifiedUtc = kb.DateModifiedUtc
        });
    }

    [HttpPost("documents")]
    public async Task<IActionResult> IngestDocument(string slug, [FromBody] IngestDocumentRequest request, CancellationToken ct)
    {
        Persona? persona = await _personaRepo.GetBySlugAsync(slug, ct);
        if (persona is null) return NotFound(new { error = "Persona not found" });

        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is null)
        {
            kb = new KnowledgeBase
            {
                KnowledgeBaseId = Guid.NewGuid(),
                PersonaId = persona.PersonaId,
                Title = $"{persona.DisplayName} Knowledge Base",
                DateCreatedUtc = DateTime.UtcNow,
                DateModifiedUtc = DateTime.UtcNow
            };
            await _knowledgeRepo.AddAsync(kb, ct);
        }

        KnowledgeDocumentDto result = await _ingestion.IngestDocumentAsync(kb.KnowledgeBaseId, request, ct);
        return Created($"/api/v2/personas/{slug}/knowledge/documents/{result.DocumentId}", result);
    }

    [HttpGet("documents")]
    public async Task<IActionResult> GetDocuments(string slug, CancellationToken ct)
    {
        Persona? persona = await _personaRepo.GetBySlugAsync(slug, ct);
        if (persona is null) return NotFound(new { error = "Persona not found" });

        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is null) return Ok(Array.Empty<object>());

        List<KnowledgeDocument> docs = await _knowledgeRepo.GetDocumentsByBaseIdAsync(kb.KnowledgeBaseId, ct);
        return Ok(docs.Select(d => new KnowledgeDocumentDto(
            d.DocumentId, d.Title, d.SourceType, d.SourceUrl, d.OriginalFileName, d.ChunkCount, d.DateCreatedUtc
        )));
    }

    [HttpPost("query")]
    public async Task<IActionResult> Query(string slug, [FromBody] KnowledgeQueryRequest request, CancellationToken ct)
    {
        Persona? persona = await _personaRepo.GetBySlugAsync(slug, ct);
        if (persona is null) return NotFound(new { error = "Persona not found" });

        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is null) return Ok(new KnowledgeQueryResponse(request.Query, []));

        KnowledgeQueryResponse response = await _ingestion.QueryAsync(kb.KnowledgeBaseId, request, ct);
        return Ok(response);
    }
}
