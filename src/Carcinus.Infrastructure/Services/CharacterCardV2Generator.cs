using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace Carcinus.Infrastructure.Services;

/// <summary>Generates Character Card V2 JSON for personae.</summary>
public sealed class CharacterCardV2Generator
{
    private readonly IConfiguration _config;

    public CharacterCardV2Generator(IConfiguration config) => _config = config;

    public CharacterCardV2 Generate(Persona persona, List<CharacterBookEntry>? bookEntries = null)
    {
        string baseUrl = _config["Web:BaseUrl"] ?? "https://carcinus.org";

        CharacterCardV2 card = new()
        {
            Data = new CharacterCardData
            {
                Name = persona.DisplayName,
                Description = persona.LongDescription ?? persona.ShortDescription ?? persona.DisplayName,
                Personality = persona.VoiceStyle ?? string.Empty,
                Scenario = persona.RoleTitle ?? string.Empty,
                FirstMes = persona.Greeting ?? string.Empty,
                MesExample = persona.ExampleDialogues ?? string.Empty,
                SystemPrompt = persona.SystemPrompt ?? string.Empty,
                PostHistoryInstructions = persona.PostHistoryInstructions ?? string.Empty,
                Tags = persona.GetTagsArray().ToList(),
                Creator = "Carcinus.org",
                CharacterVersion = persona.VersionNumber.ToString(),
                Extensions = new Dictionary<string, object>
                {
                    ["carcinus:personaUrl"] = $"{baseUrl}/persona/{persona.Slug}",
                    ["carcinus:publicProfileUrl"] = $"{baseUrl}/public/{persona.Slug}/",
                    ["carcinus:knowledgeManifestUrl"] = $"{baseUrl}/api/v2/personas/{persona.Slug}/knowledge/manifest",
                    ["carcinus:mcpManifestUrl"] = $"{baseUrl}/public/{persona.Slug}/mcp.json",
                    ["carcinus:openApiUrl"] = $"{baseUrl}/openapi/v1.json",
                    ["carcinus:lastUpdatedUtc"] = persona.DateModifiedUtc.ToString("O")
                }
            }
        };

        if (bookEntries is { Count: > 0 })
        {
            card.Data.CharacterBook = bookEntries.Select(e => new CharacterBookEntryV2
            {
                Keys = e.GetKeysArray().ToList(),
                Content = e.Content,
                Enabled = e.Enabled,
                InsertionOrder = e.InsertionOrder,
                Priority = e.Priority,
                Selective = e.Selective,
                Constant = e.Constant,
                Extensions = string.IsNullOrWhiteSpace(e.Extensions)
                    ? []
                    : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(e.Extensions) ?? []
            }).ToList();
        }

        return card;
    }
}
