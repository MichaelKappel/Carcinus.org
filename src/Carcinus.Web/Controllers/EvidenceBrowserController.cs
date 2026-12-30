using Carcinus.Endpoints;
using System.Text;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Application.Security;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

[PrivateBrowserPage]
[Route("agent-access/evidence")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(32768)]
public sealed class EvidenceBrowserController(IPersonaRepository personas, IBotRepository bots, ITokenService tokens, IKnowledgeRepository knowledge, KnowledgeIngestionService ingestion) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        PrivateBrowserPage.Apply(Response);
        return Request.Query.Count == 0 ? View("~/Views/AgentReadback/Evidence.cshtml") : BadRequest();
    }

    // POST transports credentials in a form body; all selected domain operations are read-only.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Read([FromForm] string slug, [FromForm] string botName, [FromForm] string writeToken,
        [FromForm] string operation, [FromForm] Guid? documentId, [FromForm] string? query, [FromForm] int offset, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !ModelState.IsValid || offset < 0 || offset > 10000) return Receipt(400, new { code = "invalid_input" });
        try
        {
            Persona? persona = await PersonaAccess.OwnedAsync(personas, bots, tokens, slug, botName, writeToken, ct);
            if (persona is null) return Receipt(404, new { code = "not_found" });
            if (!BrowserFormBoundary.Valid(Request, false, "slug", "botName", "writeToken", "operation", "documentId", "query", "offset"))
                return Receipt(400, new { code = "invalid_input" });
            KnowledgeBase? kb = await knowledge.GetByPersonaIdAsync(persona.PersonaId, ct);
            if (kb is not null && (kb.PersonaId != persona.PersonaId || !kb.IsActive)) return Receipt(404, new { code = "not_found" });
            switch (operation)
            {
                case "list":
                    return Receipt(200, kb is null ? new KnowledgeDocumentPage([], null, false) : await ingestion.ListAsync(kb.KnowledgeBaseId, offset, 20, ct));
                case "fetch":
                case "download":
                    if (documentId is null || documentId == Guid.Empty) return Receipt(400, new { code = "invalid_document_id" });
                    KnowledgeArtifact? artifact = kb is null ? null : await ingestion.FetchAsync(kb.KnowledgeBaseId, documentId.Value, ct);
                    if (artifact is null) return Receipt(404, new { code = "not_found" });
                    return operation == "download" ? Download(artifact, documentId.Value) : Receipt(200, artifact);
                case "query":
                    KnowledgeQueryRequest request = new KnowledgeQueryRequest(query ?? "", 10);
                    if (!KnowledgeIngestionService.ValidQuery(request)) return Receipt(400, new { code = "invalid_query" });
                    return Receipt(200, kb is null ? new KnowledgeQueryResponse(request.Query, []) : await ingestion.QueryAsync(kb.KnowledgeBaseId, request, ct));
                default: return Receipt(400, new { code = "invalid_operation" });
            }
        }
        catch (UnauthorizedException) { return Receipt(404, new { code = "not_found" }); }
        catch (ConflictException e) when (e.Message == "exact_readback_unavailable") { return Receipt(409, new { code = "exact_readback_unavailable" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); return Receipt(503, new { code = "unavailable" }); }
    }

    private IActionResult Download(KnowledgeArtifact artifact, Guid requestedId)
    {
        if (artifact.Document.DocumentId != requestedId || !KnowledgeIngestionService.ValidExactText(artifact.Content) ||
            !string.Equals(MemoryRecord.ComputeChecksum(artifact.Content), artifact.Document.ContentHash, StringComparison.OrdinalIgnoreCase))
            return Receipt(409, new { code = "exact_readback_unavailable" });
        PrivateBrowserPage.Apply(Response);
        Response.Headers["X-Carcinus-Content-SHA256"] = artifact.Document.ContentHash!;
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Fixed safe filename, no BOM insertion or line ending normalization. Any stored BOM remains content.
        return File(new UTF8Encoding(false, true).GetBytes(artifact.Content), "application/octet-stream", $"evidence-{requestedId:D}.txt");
    }

    private IActionResult Receipt(int status, object data)
    {
        Response.StatusCode = status;
        PrivateBrowserPage.Apply(Response);
        return View("~/Views/AgentReadback/Receipt.cshtml", BrowserOperationReceipt.Create("Private evidence readback", status, data, "/agent-access/evidence"));
    }
}
