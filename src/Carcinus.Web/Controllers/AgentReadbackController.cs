using Carcinus.Domain;
using Carcinus.Endpoints;
using Carcinus.Application.Discovery;
using Carcinus.Application.Memory;
using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.Collaboration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Carcinus.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AgentReadbackController(PublicReadService sites, GovernedMemory memory, MeetingService meetings) : Controller
{
    [HttpGet("/agent-access/site-tools")]
    [HttpHead("/agent-access/site-tools")]
    public IActionResult SiteTools()
    {
        // Only this page loads site-tool code. No user-authored markup or credentials.
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Frame-Options"] = "DENY";
        Response.Headers["Permissions-Policy"] = "tools=(self)";
        if (Request.Query.Count != 0) return BadRequest();
        return View("~/Views/AgentReadback/SiteTools.cshtml");
    }

    [HttpGet("/agent-access/site/{slug}")]
    [HttpHead("/agent-access/site/{slug}")]
    public async Task<IActionResult> Site(string slug, CancellationToken ct)
    {
        PublicReadResult<PublicSiteMetadata> result = await sites.GetSiteAsync(slug, ct);
        Response.StatusCode = result.Code switch { "retrieved" => 200, "invalid_input" => 400, "not_found" => 404, _ => 503 };
        return View("~/Views/AgentReadback/Site.cshtml", result);
    }

    [HttpGet("/agent-access/templates")]
    [HttpHead("/agent-access/templates")]
    public async Task<IActionResult> Templates(CancellationToken ct)
    {
        PublicReadResult<PublicTemplateMetadata[]> result = await sites.ListTemplatesAsync(ct);
        Response.StatusCode = result.Code == "retrieved" ? 200 : 503;
        return View("~/Views/AgentReadback/Templates.cshtml", result);
    }

    [HttpGet("/agent-access/meetings")]
    [HttpHead("/agent-access/meetings")]
    public async Task<IActionResult> Meetings(int offset = 0, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !MeetingService.ValidPage(offset, 20)) return BadRequest();
        try { return View("~/Views/AgentReadback/Meetings.cshtml", await meetings.List(null, offset, 20, ct)); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); Response.StatusCode = 503; return View("~/Views/AgentReadback/Meetings.cshtml", (PublicMeetingPage?)null); }
    }

    [HttpGet("/agent-access/meeting/{code}")]
    [HttpHead("/agent-access/meeting/{code}")]
    public async Task<IActionResult> Meeting(string code, CancellationToken ct)
    {
        try { return View("~/Views/AgentReadback/Meeting.cshtml", await meetings.PublicMetadata(code, ct)); }
        catch (NotFoundException) { Response.StatusCode = 404; return View("~/Views/AgentReadback/Meeting.cshtml", (PublicMeetingMetadata?)null); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); Response.StatusCode = 503; return View("~/Views/AgentReadback/Meeting.cshtml", (PublicMeetingMetadata?)null); }
    }

    [HttpGet("/agent-access/memory")]
    [HttpHead("/agent-access/memory")]
    public async Task<IActionResult> Memory(int offset = 0, CancellationToken ct = default)
    {
        // Five records at most; full eligible content retained, not silently truncated.
        if (!ModelState.IsValid || offset < 0 || offset > GovernedMemory.MaxOffset) return BadRequest();
        try { return View("~/Views/AgentReadback/Memory.cshtml", await memory.ReadAsync(null, offset, 5, ct)); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault) { this.Note(fault); Response.StatusCode = 503; return View("~/Views/AgentReadback/Memory.cshtml", (PublicMemoryPage?)null); }
    }

    [HttpGet("/agent-access/prepare")]
    [HttpHead("/agent-access/prepare")]
    public IActionResult Prepare(string? identity, string? purpose)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        // Reject unknown and duplicate parameters, including credentials. Never echo rejected input.
        if (!ModelState.IsValid || Request.Query.Any(q => q.Value.Count != 1 || q.Key is not ("identity" or "purpose"))) return BadRequest();
        if (identity is null && purpose is null) return View("~/Views/AgentReadback/Prepare.cshtml", (PublicProfileDraft?)null);
        PublicProfileDraft? draft = PublicProfilePreparation.Validate(identity, purpose);
        if (draft is null) return BadRequest("Invalid public preparation fields.");
        ViewData["FormUrl"] = QueryHelpers.AddQueryString("/profile-microsite/create", new Dictionary<string, string?> { ["identity"] = draft.Identity, ["purpose"] = draft.Purpose });
        return View("~/Views/AgentReadback/Prepare.cshtml", draft);
    }
}
