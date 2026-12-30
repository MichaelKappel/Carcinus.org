using System.Xml.Linq;
using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace Carcinus.Web.Controllers;

/// <summary>All public addresses, as a page for people and as the file that search engines read.</summary>
public sealed class SitemapController(PublicReadService publicRead, PublicReadOrigin origin, IMemoryCache cache) : Controller
{
    // Reading all profiles takes one query for every fifty of them. Crawlers come often, and nobody needs a sitemap of this very second.
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(5);

    [HttpGet("/site-map")]
    public async Task<IActionResult> Page() => await Published() is { } sites ? View("~/Views/Home/SiteMap.cshtml", sites.Select(s => new Uri(s.PublicUrl).AbsolutePath).ToList()) : StatusCode(503);

    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Xml()
    {
        // An unavailable directory is not a deletion signal.
        if (await Published() is not { } sites) return StatusCode(503);
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        XElement urls = new XElement(ns + "urlset",
            SitePages.Listed.Select(path => new XElement(ns + "url", new XElement(ns + "loc", origin.Root + path))),
            sites.Select(s => new XElement(ns + "url", new XElement(ns + "loc", s.PublicUrl), s.UpdatedUtc == default ? null : new XElement(ns + "lastmod", s.UpdatedUtc))));
        return Content(new XDocument(urls).ToString(), "application/xml; charset=utf-8");
    }

    private async Task<PublicSiteMetadata[]?> Published()
    {
        if (cache.TryGetValue(nameof(SitemapController), out PublicSiteMetadata[]? known)) return known;
        List<PublicSiteMetadata> all = new List<PublicSiteMetadata>();
        for (int? offset = 0; offset is int from;)
        {
            if ((await publicRead.ListSitesAsync(from, PublicReadCatalog.MaxPageSize, HttpContext.RequestAborted)).Data is not { } page) return null;
            all.AddRange(page.Items);
            offset = page.NextOffset;
        }
        return cache.Set(nameof(SitemapController), all.DistinctBy(s => s.PublicUrl).ToArray(), Fresh);
    }
}
