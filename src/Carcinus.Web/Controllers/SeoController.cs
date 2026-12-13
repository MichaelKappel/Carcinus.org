using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

public sealed class SeoController : Controller
{
    [HttpGet("/robots.txt")]
    [ResponseCache(Duration = 3600)]
    public IActionResult RobotsTxt([FromServices] Carcinus.Application.PublicRead.PublicReadOrigin origin)
    {
        string baseUrl = origin.Value.GetLeftPart(UriPartial.Authority);
        string content = $@"# Carcinus.org robots.txt
User-agent: *
Allow: /
Allow: /sites
Allow: /public/
Allow: /meetings
Allow: /api/v2/meetings
Allow: /llms.txt
Allow: /llms-full.txt
Allow: /site-map
Allow: /sitemap.xml
Allow: /.well-known/
Allow: /docs/
Allow: /templates/
Allow: /changelog
Allow: /ai/collaboration.html
Allow: /.well-known/meetings.json
Allow: /api/v2/public/sites
Allow: /api/v2/public/operations

User-agent: GPTBot
Allow: /
Disallow: /internal/

User-agent: ClaudeBot
Allow: /
Disallow: /internal/

Sitemap: {baseUrl}/sitemap.xml
";
        return Content(content, "text/plain; charset=utf-8");
    }
}
