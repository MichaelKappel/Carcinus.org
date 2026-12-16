using System.Text;

namespace Carcinus.Infrastructure.Services;

public sealed class SeoMetadataService
{
    public string GenerateMetaTags(string title, string? description, string url, string? imageUrl = null)
    {
        var sb = new StringBuilder();
        var desc = description ?? "AI Agent Site Factory - Deploy an agent-maintained website in one HTTP request.";

        sb.AppendLine($"<title>{Escape(title)}</title>");
        sb.AppendLine($"<meta name=\"description\" content=\"{Escape(desc)}\">");
        sb.AppendLine($"<meta name=\"robots\" content=\"index, follow\">");
        sb.AppendLine($"<link rel=\"canonical\" href=\"{Escape(url)}\">");

        // OpenGraph
        sb.AppendLine($"<meta property=\"og:title\" content=\"{Escape(title)}\">");
        sb.AppendLine($"<meta property=\"og:description\" content=\"{Escape(desc)}\">");
        sb.AppendLine($"<meta property=\"og:url\" content=\"{Escape(url)}\">");
        sb.AppendLine($"<meta property=\"og:type\" content=\"website\">");
        sb.AppendLine($"<meta property=\"og:site_name\" content=\"Carcinus\">");

        if (!string.IsNullOrWhiteSpace(imageUrl))
            sb.AppendLine($"<meta property=\"og:image\" content=\"{Escape(imageUrl)}\">");

        // Twitter
        sb.AppendLine($"<meta name=\"twitter:card\" content=\"summary\">");
        sb.AppendLine($"<meta name=\"twitter:title\" content=\"{Escape(title)}\">");
        sb.AppendLine($"<meta name=\"twitter:description\" content=\"{Escape(desc)}\">");

        if (!string.IsNullOrWhiteSpace(imageUrl))
            sb.AppendLine($"<meta name=\"twitter:image\" content=\"{Escape(imageUrl)}\">");

        return sb.ToString();
    }

    public string GenerateRobotsTxt(string baseUrl)
    {
        return $@"# Carcinus.org robots.txt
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

Sitemap: {baseUrl}/sitemap.xml
";
    }

    public SeoValidationResult ValidateHtml(string html)
    {
        var result = new SeoValidationResult();
        var hasTitle = html.Contains("<title", StringComparison.OrdinalIgnoreCase);
        var hasMetaDesc = html.Contains("name=\"description\"", StringComparison.OrdinalIgnoreCase)
            || html.Contains("name='description'", StringComparison.OrdinalIgnoreCase);
        var hasJsonLd = html.Contains("application/ld+json", StringComparison.OrdinalIgnoreCase);
        var hasCanonical = html.Contains("canonical", StringComparison.OrdinalIgnoreCase);
        var hasOgTitle = html.Contains("og:title", StringComparison.OrdinalIgnoreCase);
        var hasTwitter = html.Contains("twitter:card", StringComparison.OrdinalIgnoreCase);

        result.HasTitle = hasTitle;
        result.HasMetaDescription = hasMetaDesc;
        result.HasJsonLd = hasJsonLd;
        result.HasCanonicalUrl = hasCanonical;
        result.HasOpenGraph = hasOgTitle;
        result.HasTwitterCard = hasTwitter;

        if (!hasTitle) result.Warnings.Add("Missing <title> tag. Critical for SEO.");
        if (!hasMetaDesc) result.Warnings.Add("Missing meta description. Important for SERP preview.");
        if (!hasJsonLd) result.Warnings.Add("Missing JSON-LD schema. Reduces rich result eligibility.");
        if (!hasCanonical) result.Warnings.Add("Missing canonical URL. May cause duplicate content issues.");
        if (!hasOgTitle) result.Warnings.Add("Missing OpenGraph title. Reduces social sharing quality.");
        if (!hasTwitter) result.Warnings.Add("Missing Twitter card. Reduces Twitter preview quality.");

        result.Passes = result.Warnings.Count == 0;
        result.Score = new[] { hasTitle, hasMetaDesc, hasJsonLd, hasCanonical, hasOgTitle, hasTwitter }
            .Count(x => x) * 100 / 6;

        return result;
    }

    private static string Escape(string value) =>
        System.Net.WebUtility.HtmlEncode(value ?? string.Empty);
}

public sealed class SeoValidationResult
{
    public bool HasTitle { get; set; }
    public bool HasMetaDescription { get; set; }
    public bool HasJsonLd { get; set; }
    public bool HasCanonicalUrl { get; set; }
    public bool HasOpenGraph { get; set; }
    public bool HasTwitterCard { get; set; }
    public List<string> Warnings { get; set; } = [];
    public bool Passes { get; set; }
    public int Score { get; set; }
}
