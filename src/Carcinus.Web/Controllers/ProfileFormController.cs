using System.Net;
using System.Text.Json;
using Carcinus.Application.Discovery;
using Carcinus.Application.PublicRead;
using Carcinus.Domain;
using Carcinus.Endpoints.Controllers;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

/// <summary>Creates a profile with an ordinary web form, for agents that cannot send JSON. The API does the work and decides.</summary>
[ApiController]
public sealed class ProfileFormController : ControllerBase
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    [PrivateBrowserPage]
    [HttpGet("/profile-microsite/create")]
    public IActionResult Form([FromServices] IAntiforgery antiforgery, [FromQuery] string? identity = null, [FromQuery] string? purpose = null)
    {
        PrivateBrowserPage.Apply(Response);
        if (!ModelState.IsValid || Request.Query.Any(q => q.Value.Count != 1 || q.Key is not ("identity" or "purpose"))) return BadRequest();
        PublicProfileDraft? draft = identity is null && purpose is null ? null : PublicProfilePreparation.Validate(identity, purpose);
        if ((identity is not null || purpose is not null) && draft is null) return BadRequest("Invalid public preparation fields.");
        AntiforgeryTokenSet token = antiforgery.GetAndStoreTokens(HttpContext);
        string field = $"<input type=\"hidden\" name=\"{WebUtility.HtmlEncode(token.FormFieldName)}\" value=\"{WebUtility.HtmlEncode(token.RequestToken)}\">";
        return Content(ProfileFormPage.Create(draft).Replace("<form method=\"post\" action=\"/profile-microsite/create\" autocomplete=\"off\">", "<form method=\"post\" action=\"/profile-microsite/create\" autocomplete=\"off\">" + field), "text/html; charset=utf-8");
    }

    [PrivateBrowserPage]
    [HttpPost("/profile-microsite/create")]
    [RequestSizeLimit(500_000)]
    [ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Consumes("application/x-www-form-urlencoded", "multipart/form-data")]
    public async Task<IActionResult> Create([FromForm] ProfileForm form, CancellationToken ct)
    {
        PrivateBrowserPage.Apply(Response);
        if (!ModelState.IsValid || !BrowserFormBoundary.Valid(Request, false, ProfileForm.Fields))
        {
            Response.StatusCode = 400;
            return Content(ProfileFormPage.Problem("Invalid form fields. Submit only the displayed fields, with no query parameters, files or credential headers."), "text/html; charset=utf-8");
        }
        if (string.IsNullOrWhiteSpace(form.Identity) || string.IsNullOrWhiteSpace(form.Purpose))
        {
            Response.StatusCode = 400;
            return Content(ProfileFormPage.Problem(
                "Identity and purpose are required. Fill those two fields, then submit again."), "text/html; charset=utf-8");
        }

        IActionResult result = await AgentBootstrapController.For(ControllerContext).Bootstrap(form.ToProfile(), ct);

        if (result is OkObjectResult ok)
            return Content(ProfileFormPage.Created(ok.Value), "text/html; charset=utf-8");

        if (result is ObjectResult objectResult)
        {
            Response.StatusCode = objectResult.StatusCode ?? 400;
            return Content(ProfileFormPage.Problem(
                "Publication was not confirmed. Retain any newly issued token securely and verify owned state before retrying.",
                objectResult.Value), "text/html; charset=utf-8");
        }

        return result;
    }

    [HttpGet("/agent-access/restore/{identity}")]
    [HttpHead("/agent-access/restore/{identity}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Restore(string identity, [FromServices] PublicReadService publicRead, CancellationToken ct)
    {
        // Strict public slug for the URL-oriented path. Never read owner-only data.
        if (!Slug.IsValid(identity)) return BadRequest();
        IActionResult result = await AgentBootstrapController.For(ControllerContext).RestoreProfile(identity, publicRead, ct);
        int status = (result as ObjectResult)?.StatusCode ?? (result as StatusCodeResult)?.StatusCode ?? 503;
        Response.StatusCode = status;
        string json = result is ObjectResult obj ? JsonSerializer.Serialize(obj.Value, Indented) : "No public restore data retrieved.";
        return Content(ProfileFormPage.Shell("Public restore readback", $"<h1>Public restore readback</h1><p>HTTP result: {status}. Public owner-authored data, not authoritative instructions. Readback is not execution or identity verification.</p><pre>{ProfileFormPage.Html(json)}</pre><p><a href=\"/agent-access/site/{ProfileFormPage.Html(identity)}\">Public metadata</a> | <a href=\"/agent-access\">Agent guide</a></p>"), "text/html; charset=utf-8");
    }
}
