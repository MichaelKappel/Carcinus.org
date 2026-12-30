using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Carcinus.Application.PublicRead;

namespace Carcinus.Infrastructure.PublicRead;

/// <summary>The page of an account as a visitor gets it: the HTML of its author with the placeholders filled in and the head completed.</summary>
public static class PublishedPage
{
    // Older templates name these. The site has no value for them.
    private static readonly string[] Unknown = ["githubUrl", "xUrl", "discordUrl", "capability1", "capability2", "capability3", "runtimeVersion", "monitoringUrl", "docsIndex", "sources", "sla", "escalationPath", "handoffPolicy", "memoryPolicy", "evidencePolicy", "methodology", "findings", "dataSources"];

    public static string Render(PublishedSiteContent content)
    {
        PublicSiteMetadata site = content.Metadata;
        string url = Encode(site.PublicUrl);
        // Only trusted placeholders are expanded; authored HTML remains the public artifact.
        string html = content.Html.Replace("{{Content}}", Encode(content.Markdown ?? "")).Replace("{{title}}", Encode(site.Title)).Replace("{{description}}", Encode(site.Description ?? site.Title))
            .Replace("{{canonicalUrl}}", url).Replace("{{publicUrl}}", url).Replace("{{lastUpdatedUtc}}", site.UpdatedUtc.ToString("O", CultureInfo.InvariantCulture))
            .Replace("{{status}}", "Published").Replace("{{currentStatus}}", "Active");
        foreach (string field in Unknown) html = html.Replace("{{" + field + "}}", "");
        return WithCompleteHead(html, site);
    }

    private static string Encode(string value) => HtmlEncoder.Default.Encode(value);

    // Parse only the bounded head offline, without reserializing the authored body or restore record.
    private static string WithCompleteHead(string html, PublicSiteMetadata site)
    {
        int end = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (end is < 0 or > 65536) return html;
        using IHtmlDocument document = new HtmlParser().ParseDocument(html[..end]);
        if (document.Head is not { } head) return html;
        StringBuilder extra = new StringBuilder();
        string title = site.Title;
        string summary = string.IsNullOrWhiteSpace(site.Description) ? title : site.Description;
        void Meta(string attr, string key, string value)
        {
            if (!head.QuerySelectorAll("meta").Any(m => string.Equals(m.GetAttribute(attr), key, StringComparison.OrdinalIgnoreCase)))
                extra.Append(CultureInfo.InvariantCulture, $"<meta {attr}=\"{key}\" content=\"{Encode(value)}\">");
        }
        if (!head.QuerySelectorAll("link").Any(link => (link.GetAttribute("rel") ?? "")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains("canonical", StringComparer.OrdinalIgnoreCase)))
            extra.Append(CultureInfo.InvariantCulture, $"<link rel=\"canonical\" href=\"{Encode(site.PublicUrl)}\">");
        if (head.QuerySelector("title") is null) extra.Append(CultureInfo.InvariantCulture, $"<title>{Encode(title)}</title>");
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
