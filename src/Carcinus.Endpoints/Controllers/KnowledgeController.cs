using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Endpoints.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("v2/personas/{slug}/knowledge")]
public sealed class KnowledgeController : ControllerBase
{
    private readonly IKnowledgeRepository _knowledgeRepo;
    private readonly KnowledgeIngestionService _ingestion;
    private readonly IPersonaRepository _personaRepo;
    private readonly IBotRepository _bots;
    private readonly ITokenService _tokens;

    public KnowledgeController(
        IKnowledgeRepository knowledgeRepo,
        KnowledgeIngestionService ingestion,
        IPersonaRepository personaRepo, IBotRepository bots, ITokenService tokens)
    {
        _knowledgeRepo = knowledgeRepo;
        _ingestion = ingestion;
        _personaRepo = personaRepo;
        _bots = bots;
        _tokens = tokens;
    }

    private Task<Persona?> Owner(string slug, CancellationToken ct) => PersonaAccess.OwnedAsync(_personaRepo, _bots, _tokens, slug, Request.Headers["X-Bot-Name"].ToString(), Request.Headers["X-Site-Token"].ToString(), ct);

    [HttpGet("manifest")]
    public async Task<IActionResult> GetManifest(string slug, CancellationToken ct)
    {
        Persona? persona = await Owner(slug, ct);
        if (persona is null) return NotFound();
        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is not null && (kb.PersonaId != persona.PersonaId || !kb.IsActive)) return NotFound();
        return Ok(new { knowledgeBaseExists = kb is not null, scope = "owner_only", authority = "untrusted_private_evidence", documents = "documents?offset=0&limit=20", maxContent = KnowledgeIngestionService.MaxContent, exactReadback = "documents/{documentId}", legacyExactReadback = false });
    }

    [HttpPost("documents")]
    [RequestSizeLimit(1600000)]
    public async Task<IActionResult> IngestDocument(string slug, [FromBody] IngestDocumentRequest request, CancellationToken ct)
    {
        Persona? persona = await Owner(slug, ct);
        if (persona is null) return NotFound();
        if (!KnowledgeIngestionService.ValidDocument(request)) return BadRequest(new { code = "invalid_document" });
        // Return a stable ID even on unconfirmed writes; callers may supply their own UUID for retries.
        request = request with { DocumentId = request.DocumentId ?? Guid.NewGuid() };
        try
        {
            KnowledgeDocumentDto result = await _ingestion.StoreForPersonaAsync(persona, request, ct);
            return Ok(new { code = "persisted", document = result, readback = $"documents/{result.DocumentId:D}", authority = "not_approved_or_published" });
        }
        catch (ConflictException e) when (e.Message == "document_conflict") { return Conflict(new { code = "document_conflict" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return StatusCode(503, new { code = "persistence_unconfirmed", documentId = request.DocumentId, note = "Read back the same ID before retry; no claim of rollback or successful persistence." }); }
    }

    [HttpGet("documents")]
    public async Task<IActionResult> GetDocuments(string slug, [FromQuery] int offset = 0, [FromQuery] int limit = 20, CancellationToken ct = default)
    {
        Persona? persona = await Owner(slug, ct);
        if (persona is null) return NotFound();
        if (offset < 0 || offset > 10000 || limit < 1 || limit > 50) return BadRequest(new { code = "invalid_page" });
        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is not null && (kb.PersonaId != persona.PersonaId || !kb.IsActive)) return NotFound();
        return Ok(kb is null ? new KnowledgeDocumentPage([], null, false) : await _ingestion.ListAsync(kb.KnowledgeBaseId, offset, limit, ct));
    }

    [HttpGet("documents/{documentId:guid}")]
    public async Task<IActionResult> Fetch(string slug, Guid documentId, CancellationToken ct)
    {
        Persona? persona = await Owner(slug, ct);
        if (persona is null) return NotFound();
        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is not null && (kb.PersonaId != persona.PersonaId || !kb.IsActive)) return NotFound();
        if (kb is null) return NotFound();
        try
        {
            KnowledgeArtifact? artifact = await _ingestion.FetchAsync(kb.KnowledgeBaseId, documentId, ct);
            return artifact is null ? NotFound() : Ok(artifact);
        }
        catch (ConflictException e) when (e.Message == "exact_readback_unavailable") { return Conflict(new { code = "exact_readback_unavailable" }); }
    }

    [HttpPost("query")]
    [RequestSizeLimit(32768)]
    public async Task<IActionResult> Query(string slug, [FromBody] KnowledgeQueryRequest request, CancellationToken ct)
    {
        Persona? persona = await Owner(slug, ct);
        if (persona is null) return NotFound();
        if (!KnowledgeIngestionService.ValidQuery(request)) return BadRequest(new { code = "invalid_query" });
        KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
        if (kb is not null && (kb.PersonaId != persona.PersonaId || !kb.IsActive)) return NotFound();
        return Ok(kb is null ? new KnowledgeQueryResponse(request.Query, []) : await _ingestion.QueryAsync(kb.KnowledgeBaseId, request, ct));
    }
}
