using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

public sealed class SeoController(PublicReadOrigin origin) : Controller
{
    private const string Rules = """
        # Carcinus.org robots.txt
        User-agent: *
        Disallow: /internal/
        Allow: /
        Allow: /ai-sites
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
        Allow: /teleodynamic-ai-carcinus
        Allow: /agent-access/answers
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
        """;

    [HttpGet("/robots.txt")]
    [ResponseCache(Duration = 3600)]
    public IActionResult RobotsTxt() => Content($"{Rules}\n\nSitemap: {origin.Root}/sitemap.xml\n", "text/plain; charset=utf-8");
}
