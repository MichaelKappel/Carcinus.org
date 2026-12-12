using System.Text.Json.Serialization;

namespace Carcinus.Application.DTOs;

/// <summary>Character Card V2 specification (chara_card_v2).</summary>
public sealed class CharacterCardV2
{
    [JsonPropertyName("spec")]
    public string Spec { get; set; } = "chara_card_v2";

    [JsonPropertyName("spec_version")]
    public string SpecVersion { get; set; } = "2.0";

    [JsonPropertyName("data")]
    public CharacterCardData Data { get; set; } = new();
}

public sealed class CharacterCardData
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("personality")]
    public string Personality { get; set; } = string.Empty;

    [JsonPropertyName("scenario")]
    public string Scenario { get; set; } = string.Empty;

    [JsonPropertyName("first_mes")]
    public string FirstMes { get; set; } = string.Empty;

    [JsonPropertyName("mes_example")]
    public string MesExample { get; set; } = string.Empty;

    [JsonPropertyName("system_prompt")]
    public string SystemPrompt { get; set; } = string.Empty;

    [JsonPropertyName("post_history_instructions")]
    public string PostHistoryInstructions { get; set; } = string.Empty;

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];

    [JsonPropertyName("creator")]
    public string Creator { get; set; } = string.Empty;

    [JsonPropertyName("character_version")]
    public string CharacterVersion { get; set; } = "1.0";

    [JsonPropertyName("extensions")]
    public Dictionary<string, object> Extensions { get; set; } = [];

    [JsonPropertyName("character_book")]
    public List<CharacterBookEntryV2>? CharacterBook { get; set; }
}

public sealed class CharacterBookEntryV2
{
    [JsonPropertyName("keys")]
    public List<string> Keys { get; set; } = [];

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("insertion_order")]
    public int InsertionOrder { get; set; }

    [JsonPropertyName("priority")]
    public int Priority { get; set; }

    [JsonPropertyName("selective")]
    public bool Selective { get; set; }

    [JsonPropertyName("constant")]
    public bool Constant { get; set; }

    [JsonPropertyName("extensions")]
    public Dictionary<string, object> Extensions { get; set; } = [];
}
