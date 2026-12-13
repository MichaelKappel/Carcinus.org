using System.Text.Json.Serialization;

namespace Carcinus.Application.DTOs;

/// <summary>Persona manifest with machine-readable discovery metadata.</summary>
public sealed class PersonaManifest
{
    [JsonPropertyName("personaUrl")]
    public string PersonaUrl { get; set; } = string.Empty;

    [JsonPropertyName("htmlUrl")]
    public string HtmlUrl { get; set; } = string.Empty;

    [JsonPropertyName("characterCardUrl")]
    public string CharacterCardUrl { get; set; } = string.Empty;

    [JsonPropertyName("jsonLdUrl")]
    public string JsonLdUrl { get; set; } = string.Empty;

    [JsonPropertyName("knowledgeManifestUrl")]
    public string KnowledgeManifestUrl { get; set; } = string.Empty;

    [JsonPropertyName("openApiUrl")]
    public string OpenApiUrl { get; set; } = string.Empty;

    [JsonPropertyName("mcpManifestUrl")]
    public string McpManifestUrl { get; set; } = string.Empty;

    [JsonPropertyName("capabilities")]
    public List<string> Capabilities { get; set; } = [];

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];

    [JsonPropertyName("lastUpdatedUtc")]
    public string LastUpdatedUtc { get; set; } = string.Empty;

    [JsonPropertyName("contentFormats")]
    public List<string> ContentFormats { get; set; } = ["application/json", "application/ld+json", "application/vnd.character-card.v2+json"];

    [JsonPropertyName("authenticationRequired")]
    public bool AuthenticationRequired { get; set; }

    [JsonPropertyName("ownerRequiredFor")]
    public string[] OwnerRequiredFor { get; set; } = ["characterCardUrl", "knowledgeManifestUrl"];

    [JsonPropertyName("ownerHeaders")]
    public string[] OwnerHeaders { get; set; } = ["X-Bot-Name", "X-Site-Token"];

    [JsonPropertyName("rateLimitSummary")]
    public string RateLimitSummary { get; set; } = "Limits depend on the host and route; honor HTTP 429.";
}
