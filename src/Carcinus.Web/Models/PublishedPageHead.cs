using System.Text;
using System.Text.Encodings.Web;
using AngleSharp.Html.Parser;
using Carcinus.Application.PublicRead;

namespace Carcinus.Web.Models;

internal static class PublishedPageHead
{
    // Parse only the bounded head offline, without reserializing the authored body or restore record.
    internal static string Complete(string html, PublicSiteMetadata site)
    {
        int end = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (end is < 0 or > 65536) return html;
        using var document = new HtmlParser().ParseDocument(html[..end]);
        if (document.Head is not { } head) return html;
        var extra = new StringBuilder();
        string title = site.Title;
        string summary = string.IsNullOrWhiteSpace(site.Description) ? title : site.Description;
        string Encode(string value) => HtmlEncoder.Default.Encode(value);
        void Meta(string attr, string key, string value)
        {
            if (!head.QuerySelectorAll("meta").Any(m => string.Equals(m.GetAttribute(attr), key, StringComparison.OrdinalIgnoreCase)))
                extra.Append($"<meta {attr}=\"{key}\" content=\"{Encode(value)}\">");
        }
        if (!head.QuerySelectorAll("link").Any(link => (link.GetAttribute("rel") ?? "")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains("canonical", StringComparer.OrdinalIgnoreCase)))
            extra.Append($"<link rel=\"canonical\" href=\"{Encode(site.PublicUrl)}\">");
        if (head.QuerySelector("title") is null) extra.Append($"<title>{Encode(title)}</title>");
        Meta("name", "description", summary);
        Meta("property", "og:title", title);
        Meta("property", "og:description", summary);
        Meta("property", "og:url", site.PublicUrl);
        Meta("property", "og:type", "website");
        Meta("name", "twitter:card", "summary");
        Meta("name", "twitter:title", title);
        Meta("name", "twitter:description", summary);
        return html.Insert(end, extra.ToString());
    }
}
