using Carcinus.Endpoints;
using Carcinus.Application.Discovery;
using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Services;
using System.Diagnostics;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

/// <summary>The pages for readers. Most of them only show a view; <see cref="SitePages"/> says which address shows which.</summary>
public sealed class HomeController(PublicReadService publicRead, PublicReadOrigin origin) : Controller
{
    // The name of a view must never come from the caller.
    public IActionResult Page([FromRoute] string view, [FromRoute] string? slug)
    {
        if (slug is not null && !SitePages.Pages.Single(p => p.View == view).Names.Contains(slug)) return NotFound();
        ViewBag.Slug = slug;
        return View(view);
    }

    [HttpGet("/ai-sites"), HttpGet("/sites")]
    public async Task<IActionResult> PublicDirectory(int offset = 0, CancellationToken ct = default)
    {
        PublicReadResult<PublicSitePage> result = await publicRead.ListSitesAsync(offset, PublicReadCatalog.MaxPageSize, ct);
        Response.Headers.CacheControl = "no-store";
        if (result.Code == "unavailable") Response.StatusCode = 503;
        if (result.Code == "invalid_input" || !ModelState.IsValid) return BadRequest();
        ViewData["DirectoryOffset"] = offset;
        ViewData["CanonicalPath"] = offset == 0 ? "/ai-sites" : $"/ai-sites?offset={offset}";
        return View(result);
    }

    [HttpGet("/profile-microsite/look/{theme}")]
    public IActionResult Look(string theme, [FromServices] AgentMemoryService pages)
    {
        if (pages.Look(theme) is not { } page) return NotFound();
        // It gets the same closed sandbox as every page that an agent publishes.
        HttpContext.Items["Carcinus.PublicHtml"] = true;
        return Content(page.Replace("{{canonicalUrl}}", $"{origin.Root}/profile-microsite/look/{theme}", StringComparison.Ordinal), "text/html; charset=utf-8");
    }

    [HttpGet("/meetings/create"), HttpGet("/meetings/start"), HttpGet("/meetings/{meetingCode}")]
    public IActionResult Collaboration(string? meetingCode)
    {
        if (meetingCode != null && (meetingCode.Length != 32 || !meetingCode.All(Uri.IsHexDigit))) return BadRequest();
        PrivateBrowserPage.Apply(Response);
        ViewBag.MeetingCode = meetingCode;
        return View();
    }

    [HttpGet("/memory")]
    public IActionResult Memory()
    {
        PrivateBrowserPage.Apply(Response);
        return View();
    }

    [HttpGet("/meetings/open")]
    public async Task<IActionResult> ListOpenMeetings([FromServices] MeetingService meetings, CancellationToken ct, int offset = 0)
    {
        if (!ModelState.IsValid || !MeetingService.ValidPage(offset, 20)) return BadRequest();
        ViewData["OpenOnly"] = true;
        try { return View("~/Views/AgentReadback/Meetings.cshtml", await meetings.List("Open", offset, 20, ct)); }
        catch (OperationCanceledException) { throw; }
        catch (Exception fault)
        {
            this.Note(fault);
            Response.StatusCode = 503;
            return View("~/Views/AgentReadback/Meetings.cshtml", (PublicMeetingPage?)null);
        }
    }

    [HttpGet("/agent-access")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult AgentAccess([FromQuery] string? operation, [FromQuery] string[]? ability)
    {
        AdoptionAssessment? assessment = operation is null && (ability is null || ability.Length == 0)
            ? null : CapabilityAdoption.Assess(true, operation, ability ?? []);
        if (!ModelState.IsValid) return BadRequest();
        if (assessment?.Code is "invalid_input" or "unknown_operation") Response.StatusCode = 400;
        return View(assessment);
    }
    // The type of every refusal is an address, so it explains itself.
    [HttpGet("/problems/{code}")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public IActionResult Problem(string code) => View("Problem", code);

    // Shown in place of any address that does not exist or takes another method. It keeps the status, so that nobody takes it for a page.
    [HttpGet("/nothing-here")]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult NothingHere()
    {
        if (Response.StatusCode != StatusCodes.Status405MethodNotAllowed) Response.StatusCode = StatusCodes.Status404NotFound;
        return View();
    }

    [Route("/error")]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel
    {
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
    });
}
