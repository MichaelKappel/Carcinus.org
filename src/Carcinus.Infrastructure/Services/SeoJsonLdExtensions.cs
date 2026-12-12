using System.Text.Json;

namespace Carcinus.Infrastructure.Services;

internal sealed class SeoJsonLdExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static string GenerateFaqSchema(string title, Dictionary<string, string> questions)
    {
        var mainEntity = questions.Select(q => new
        {
            type = "Question",
            name = q.Key,
            acceptedAnswer = new { type = "Answer", text = q.Value }
        }).ToArray();

        var obj = new { context = "https://schema.org", type = "FAQPage", name = title, mainEntity };
        return ToScriptTag(obj);
    }

    public static string GenerateHowToSchema(string name, string description, string[] steps)
    {
        var stepList = steps.Select((s, i) => new
        {
            type = "HowToStep",
            position = i + 1,
            text = s
        }).ToArray();

        var obj = new { context = "https://schema.org", type = "HowTo", name, description, step = stepList };
        return ToScriptTag(obj);
    }

    public static string GenerateArticleSchema(string title, string description, string url, string? author = null, string? datePublished = null)
    {
        var obj = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Article",
            ["headline"] = title,
            ["description"] = description,
            ["url"] = url
        };
        if (author is not null) obj["author"] = new { type = "Person", name = author };
        if (datePublished is not null) obj["datePublished"] = datePublished;
        return ToScriptTag(obj);
    }

    private static string ToScriptTag(object obj)
    {
        var json = JsonSerializer.Serialize(obj, JsonOptions);
        return $"<script type=\"application/ld+json\">{json}</script>";
    }
}
