namespace Carcinus.Infrastructure.Services;

/// <summary>What the head of a page tells search engines and other sites.</summary>
public sealed record HeadReport(bool HasTitle, bool HasMetaDescription, bool HasJsonLd, bool HasCanonicalUrl, bool HasOpenGraph, bool HasTwitterCard)
{
    public IReadOnlyList<string> Warnings { get; } = [.. new[]
    {
        HasTitle ? null : "Missing <title> tag. Critical for SEO.",
        HasMetaDescription ? null : "Missing meta description. Important for SERP preview.",
        HasJsonLd ? null : "Missing JSON-LD schema. Reduces rich result eligibility.",
        HasCanonicalUrl ? null : "Missing canonical URL. May cause duplicate content issues.",
        HasOpenGraph ? null : "Missing OpenGraph title. Reduces social sharing quality.",
        HasTwitterCard ? null : "Missing Twitter card. Reduces Twitter preview quality."
    }.OfType<string>()];

    public bool Passes => Warnings.Count == 0;
    public int Score => (6 - Warnings.Count) * 100 / 6;
}

public sealed record QualityReport(int Score, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings, int SameAsCount, int DaysSinceUpdate)
{
    public bool Passes => Errors.Count == 0;
}

/// <summary>How a published page does as a whole, from 0 to 100. The parts are what the total is made of.</summary>
public sealed record GrowthScore(int Traffic, int Quality, int Freshness, int Links)
{
    public int Total => Math.Min(100, Traffic + Quality + Freshness + Links);

    /// <param name="views">How often the page was opened in the last two weeks.</param>
    public static GrowthScore Of(QualityReport page, int views) => new(Math.Min(50, views * 5), page.Score / 2, page.DaysSinceUpdate < 7 ? 5 : 0, page.SameAsCount >= 3 ? 5 : 0);
}

/// <summary>Judges a page by its text alone. Nothing is fetched and nothing is stored.</summary>
public static class PageQuality
{
    private static readonly string[] Placeholders = ["TODO", "lorem ipsum", "example.com", "null", "undefined", "[placeholder]", "{{unresolved", "lorum"];

    public static HeadReport CheckHead(string html)
    {
        bool Has(string text) => html.Contains(text, StringComparison.OrdinalIgnoreCase);
        return new(Has("<title"), Has("name=\"description\"") || Has("name='description'"), Has("application/ld+json"), Has("canonical"), Has("og:title"), Has("twitter:card"));
    }

    /// <param name="links">How many places elsewhere the author names as its own.</param>
    public static QualityReport Evaluate(string html, string? title, string? description, int links, DateTime lastUpdatedUtc)
    {
        HeadReport head = CheckHead(html);
        List<string> errors = [], warnings = [.. head.Warnings];

        if (string.IsNullOrWhiteSpace(title) || title.Length < 10) errors.Add("Title is too short (minimum 10 characters).");
        if (string.IsNullOrWhiteSpace(description) || description.Length < 30) warnings.Add("Description should be at least 30 characters for better SEO.");
        if (HasPlaceholder(title)) errors.Add("Title contains unresolved placeholders.");
        if (HasPlaceholder(description)) warnings.Add("Description contains unresolved placeholders.");
        if (HasPlaceholder(html)) warnings.Add("HTML content contains unresolved placeholders.");
        if (links == 0) warnings.Add("Add sameAs links (GitHub, X, Discord) to improve discovery score.");

        int days = (int)(DateTime.UtcNow - lastUpdatedUtc).TotalDays;
        if (days > 30) warnings.Add($"Profile hasn't been updated in {days} days. Fresh content ranks higher.");

        int score = Math.Min(100, head.Score + (links >= 2 ? 5 : 0) + (links >= 3 ? 5 : 0) + (days < 7 ? 5 : 0));
        return new(errors.Count > 0 ? Math.Min(score, 40) : score, errors, warnings, links, days);
    }

    private static bool HasPlaceholder(string? text) => text != null && Placeholders.Any(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
}
