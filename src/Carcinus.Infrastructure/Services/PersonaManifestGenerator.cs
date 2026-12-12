using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace Carcinus.Infrastructure.Services;

/// <summary>Generates machine-readable persona manifests.</summary>
public sealed class PersonaManifestGenerator
{
    private readonly IConfiguration _config;

    public PersonaManifestGenerator(IConfiguration config) => _config = config;

    public PersonaManifest Generate(Persona persona)
    {
        string baseUrl = _config["Web:BaseUrl"] ?? "https://carcinus.org";

        return new PersonaManifest
        {
            PersonaUrl = $"{baseUrl}/persona/{persona.Slug}",
            HtmlUrl = $"{baseUrl}/public/{persona.Slug}/",
            CharacterCardUrl = $"{baseUrl}/public/{persona.Slug}/character-card.json",
            JsonLdUrl = $"{baseUrl}/public/{persona.Slug}/schema.jsonld",
            KnowledgeManifestUrl = $"{baseUrl}/api/v2/personas/{persona.Slug}/knowledge/manifest",
            OpenApiUrl = $"{baseUrl}/openapi/v1.json",
            McpManifestUrl = $"{baseUrl}/public/{persona.Slug}/mcp.json",
            Capabilities = persona.GetCapabilitiesArray().ToList(),
            Tags = persona.GetTagsArray().ToList(),
            LastUpdatedUtc = persona.DateModifiedUtc.ToString("O")
        };
    }
}
