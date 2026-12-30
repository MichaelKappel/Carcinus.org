using Carcinus.Endpoints;
using Carcinus.Application.DTOs;
using Carcinus.Application.Security;
using Carcinus.Domain;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Carcinus.Domain.Entities;

namespace Carcinus.Web.Controllers;

[PrivateBrowserPage]
[Route("agent-access/evidence/store")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(1_600_000)]
[RequestFormLimits(MultipartBodyLengthLimit = 1_600_000, ValueLengthLimit = 1_100_000, ValueCountLimit = 32)]
public sealed class EvidenceIntakeBrowserController(IPersonaRepository personas, IBotRepository bots, ITokenService tokens, KnowledgeIngestionService ingestion) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        PrivateBrowserPage.Apply(Response);
        if (Request.Query.Count != 0) return BadRequest();
        // An identifier for a possible future submission, not a stored record.
        return View("~/Views/AgentReadback/StoreEvidence.cshtml", Guid.NewGuid());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Store([FromForm] string slug, [FromForm] string botName, [FromForm] string writeToken,
        [FromForm] Guid documentId, [FromForm] string title, [FromForm] string sourceType,
        [FromForm] string? content, [FromForm] IFormFile? evidenceFile, CancellationToken ct)
    {
        if (!ModelState.IsValid || Request.Query.Count != 0 || !Request.HasFormContentType || documentId == Guid.Empty)
            return Receipt(400, new { code = "invalid_input" });
        bool writeAttempted = false;
        try
        {
            Persona? persona = await PersonaAccess.OwnedAsync(personas, bots, tokens, slug, botName, writeToken, ct);
            if (persona is null) return Receipt(404, new { code = "not_found" });
            if (!BrowserFormBoundary.Valid(Request, true, "slug", "botName", "writeToken", "documentId", "title", "sourceType", "content"))
                return Receipt(400, new { code = "invalid_input" });
            string? text = await BrowserEvidenceInput.ReadAsync(content, evidenceFile, ct);
            if (text is null) return Receipt(400, new { code = "invalid_document_text" });
            // Never use an uploaded filename as a filesystem path or fetch a supplied URL.
            IngestDocumentRequest request = new IngestDocumentRequest(title, text, sourceType, DocumentId: documentId);
            if (!KnowledgeIngestionService.ValidDocument(request)) return Receipt(400, new { code = "invalid_document" });
            writeAttempted = true;
            KnowledgeDocumentDto result = await ingestion.StoreForPersonaAsync(persona, request, ct);
            return Receipt(200, new { code = "persisted", document = result, authority = "not_approved_or_published", readback = "/agent-access/evidence", note = "Use the same persona and document UUID with verified owner credentials to retrieve and verify content." });
        }
        catch (UnauthorizedException) { return Receipt(404, new { code = "not_found" }); }
        catch (ConflictException e) when (e.Message == "document_conflict") { return Receipt(409, new { code = "document_conflict", documentId }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return writeAttempted ? Receipt(503, new { code = "persistence_unconfirmed", documentId, note = "Verify the same UUID using the private evidence readback form before retrying. No claim of rollback or success." }) : Receipt(503, new { code = "unavailable", note = "No evidence write attempted." }); }
    }

    private IActionResult Receipt(int status, object data)
    {
        Response.StatusCode = status;
        PrivateBrowserPage.Apply(Response);
        return View("~/Views/AgentReadback/Receipt.cshtml", BrowserOperationReceipt.Create("Private evidence intake result", status, data, "/agent-access/evidence"));
    }
}
