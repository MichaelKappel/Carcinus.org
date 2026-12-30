using Carcinus.Application.PublicRead;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;

namespace Carcinus.Infrastructure.Services;

/// <summary>Generates machine-readable persona manifests.</summary>
public sealed class PersonaManifestGenerator(PublicReadOrigin origin)
{
    public PersonaManifest Generate(Persona persona)
    {
        string baseUrl = origin.Root;

        return new PersonaManifest
        {
            PersonaUrl = $"{baseUrl}/api/v2/personas/{persona.Slug}",
            HtmlUrl = string.Empty, // Independent persona slug is not proof of published microsite.
            CharacterCardUrl = $"{baseUrl}/api/v2/personas/{persona.Slug}/character-card",
            JsonLdUrl = $"{baseUrl}/api/v2/personas/{persona.Slug}/jsonld",
            KnowledgeManifestUrl = $"{baseUrl}/api/v2/personas/{persona.Slug}/knowledge/manifest",
            OpenApiUrl = $"{baseUrl}/.well-known/openapi.json",
            McpManifestUrl = $"{baseUrl}/mcp/manifest.json",
            Capabilities = persona.GetCapabilitiesArray().ToList(),
            Tags = persona.GetTagsArray().ToList(),
            AuthenticationRequired = true, // Card and knowledge links require owner credentials.
            LastUpdatedUtc = persona.DateModifiedUtc.ToString("O")
        };
    }
}
