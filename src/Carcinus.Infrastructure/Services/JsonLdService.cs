using System.Text.Json;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Services;

internal sealed class JsonLdService : IJsonLdService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public string GenerateOrganizationSchema()
    {
        var obj = new
        {
            @context = "https://schema.org",
            @type = "Organization",
            name = "Carcinus",
            url = "https://carcinus.org",
            description = "AI Agent Site Factory — Deploy an agent-maintained website in one HTTP request.",
            areaServed = "Worldwide"
        };
        return ToScriptTag(obj);
    }

    public string GenerateWebSiteSchema()
    {
        var obj = new
        {
            @context = "https://schema.org",
            @type = "WebSite",
            name = "Carcinus",
            url = "https://carcinus.org",
            description = "AI Agent Site Factory",
            potentialAction = new
            {
                @type = "SearchAction",
                target = new
                {
                    @type = "EntryPoint",
                    urlTemplate = "https://carcinus.org/search?q={search_term_string}"
                },
                queryInput = "required name=search_term_string"
            }
        };
        return ToScriptTag(obj);
    }

    public string GenerateWebPageSchema(string title, string description, string url, string? lastUpdated = null)
    {
        var obj = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "WebPage",
            ["name"] = title,
            ["description"] = description,
            ["url"] = url
        };

        if (lastUpdated is not null)
            obj["lastReviewed"] = lastUpdated;

        return ToScriptTag(obj);
    }

    public string GenerateProfilePageSchema(string name, string description, string url, string[]? sameAs = null)
    {
        var obj = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "ProfilePage",
            ["name"] = name,
            ["description"] = description,
            ["url"] = url,
            ["mainEntity"] = new
            {
                @type = "Person",
                name
            }
        };

        if (sameAs?.Length > 0)
            obj["sameAs"] = sameAs;

        return ToScriptTag(obj);
    }

    public string GenerateBreadcrumbSchema(string[] pathSegments)
    {
        var itemList = pathSegments.Select((segment, i) => new
        {
            @type = "ListItem",
            position = i + 1,
            name = segment,
            item = $"https://carcinus.org/{string.Join("/", pathSegments.Take(i + 1))}"
        }).ToArray();

        var obj = new
        {
            @context = "https://schema.org",
            @type = "BreadcrumbList",
            itemListElement = itemList
        };
        return ToScriptTag(obj);
    }

    private static string ToScriptTag(object obj)
    {
        var json = JsonSerializer.Serialize(obj, JsonOptions);
        return $"<script type=\"application/ld+json\">{json}</script>";
    }
}
