using Carcinus.Infrastructure.Services;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Services;

public sealed class QualityScoreService
{
    private readonly SeoMetadataService _seo;
    private static readonly string[] PlaceholderTokens = ["TODO", "lorem ipsum", "example.com", "null", "undefined", "[placeholder]", "{{unresolved", "lorum"];

    public QualityScoreService(SeoMetadataService seo) => _seo = seo;

    public QualityScoreResult Evaluate(string html, string? title, string? description, string[]? sameAs, DateTime lastUpdatedUtc)
    {
        var seoResult = _seo.ValidateHtml(html);
        var warnings = seoResult.Warnings.ToList();
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(title) || title.Length < 10)
            errors.Add("Title is too short (minimum 10 characters).");

        if (string.IsNullOrWhiteSpace(description) || description.Length < 30)
            warnings.Add("Description should be at least 30 characters for better SEO.");

        if (title is not null && ContainsPlaceholder(title)) errors.Add("Title contains unresolved placeholders.");
        if (description is not null && ContainsPlaceholder(description)) warnings.Add("Description contains unresolved placeholders.");
        if (html is not null && ContainsPlaceholder(html)) warnings.Add("HTML content contains unresolved placeholders.");

        int sameAsCount = sameAs?.Length ?? 0;
        if (sameAsCount == 0) warnings.Add("Add sameAs links (GitHub, X, Discord) to improve discovery score.");
        if (sameAsCount >= 3) seoResult.Score += 5;

        int daysSinceUpdate = (int)(DateTime.UtcNow - lastUpdatedUtc).TotalDays;
        if (daysSinceUpdate > 30) warnings.Add($"Profile hasn't been updated in {daysSinceUpdate} days. Fresh content ranks higher.");

        int finalScore = Math.Min(100, seoResult.Score + (sameAsCount >= 2 ? 5 : 0) + (daysSinceUpdate < 7 ? 5 : 0));
        if (errors.Count > 0) finalScore = Math.Min(finalScore, 40);

        return new QualityScoreResult(
            finalScore,
            errors.Count == 0,
            errors,
            warnings,
            sameAsCount,
            daysSinceUpdate
        );
    }

    private static bool ContainsPlaceholder(string text) =>
        PlaceholderTokens.Any(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
}

public sealed record QualityScoreResult(
    int Score,
    bool Passes,
    List<string> Errors,
    List<string> Warnings,
    int SameAsCount,
    int DaysSinceUpdate
);
