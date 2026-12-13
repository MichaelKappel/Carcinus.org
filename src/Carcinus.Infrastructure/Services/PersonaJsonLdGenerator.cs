using Carcinus.Application.PublicRead;
using System.Text;
using System.Text.Json;
using Carcinus.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace Carcinus.Infrastructure.Services;

/// <summary>Generates JSON-LD semantic metadata for personae.</summary>
public sealed class PersonaJsonLdGenerator
{
    private readonly IConfiguration _config;

    public PersonaJsonLdGenerator(IConfiguration config) => _config = config;

    public string GenerateJsonLd(Persona persona)
    {
        string baseUrl = PublicReadService.ParseOrigin(_config["Web:BaseUrl"]).Value.GetLeftPart(UriPartial.Authority);
        string personaUrl = $"{baseUrl}/api/v2/personas/{persona.Slug}";

        Dictionary<string, object> graph = new()
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "ProfilePage",
            ["name"] = persona.DisplayName,
            ["url"] = personaUrl
        };

        Dictionary<string, object> mainEntity = new()
        {
            ["@type"] = "SoftwareApplication",
            ["name"] = persona.DisplayName,
            ["description"] = persona.LongDescription ?? persona.ShortDescription ?? string.Empty,
            ["url"] = personaUrl
        };

        string[] sameAs = persona.GetSameAsArray();
        if (sameAs.Length > 0) mainEntity["sameAs"] = sameAs;
        if (!string.IsNullOrWhiteSpace(persona.AvatarUrl)) mainEntity["image"] = persona.AvatarUrl;

        string[] caps = persona.GetCapabilitiesArray();
        if (caps.Length > 0) mainEntity["knowsAbout"] = caps;

        mainEntity["creator"] = new Dictionary<string, object>
        {
            ["@type"] = "Organization",
            ["name"] = "Carcinus.org",
            ["url"] = baseUrl
        };

        mainEntity["dateCreated"] = persona.DateCreatedUtc.ToString("O");
        mainEntity["dateModified"] = persona.DateModifiedUtc.ToString("O");

        graph["mainEntity"] = mainEntity;

        string[] tags = persona.GetTagsArray();
        if (tags.Length > 0)
        {
            List<Dictionary<string, object>> hasParts = new();
            foreach (string tag in tags)
            {
                hasParts.Add(new Dictionary<string, object>
                {
                    ["@type"] = "CreativeWork",
                    ["name"] = tag
                });
            }
            mainEntity["hasPart"] = hasParts;
        }

        return JsonSerializer.Serialize(graph, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
    }
}
