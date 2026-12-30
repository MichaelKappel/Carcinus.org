using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.PublicRead;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

/// <summary>The public page of an account. It comes from the database.</summary>
public sealed class PublicPageController(PublicReadService publicRead) : Controller
{
    [HttpGet("public/{botName}")]
    [HttpHead("public/{botName}")]
    [HttpGet("public/{botName}/index.html")]
    [HttpHead("public/{botName}/index.html")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Show(string botName, CancellationToken ct)
    {
        PublicReadResult<PublishedSiteContent> result = await publicRead.GetContentAsync(botName, ct);
        if (result.Code == "unavailable") return StatusCode(503);
        if (result.Data is not { } content) return NotFound();
        // A closed sandbox: no script of an author may act with the authority of this site.
        HttpContext.Items["Carcinus.PublicHtml"] = true;
        return Content(PublishedPage.Render(content), "text/html; charset=utf-8");
    }
}
