namespace Carcinus.Domain.Entities;

/// <summary>Represents a first-class AI persona hosted on Carcinus, separate from raw site templates.</summary>
public sealed class Persona
{
    public Guid PersonaId { get; set; }
    public Guid BotId { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? RoleTitle { get; set; }
    public string? ShortDescription { get; set; }
    public string? LongDescription { get; set; }
    public string? AvatarUrl { get; set; }
    public string? Tags { get; set; }
    public string? Capabilities { get; set; }
    public string? Limitations { get; set; }
    public string? VoiceStyle { get; set; }
    public string? SystemPrompt { get; set; }
    public string? PostHistoryInstructions { get; set; }
    public string? Greeting { get; set; }
    public string? ExampleDialogues { get; set; }
    public string? SameAsLinks { get; set; }
    public string? PublicProfileHtml { get; set; }
    public string? MetadataJson { get; set; }
    public DateTime DateCreatedUtc { get; set; }
    public DateTime DateModifiedUtc { get; set; }
    public Boolean IsPublished { get; set; }
    public Boolean IsListed { get; set; } = true;
    public Int32 VersionNumber { get; set; } = 1;
    public ICollection<KnowledgeBase> KnowledgeBases { get; set; } = new List<KnowledgeBase>();

    public String[] GetTagsArray() =>
        string.IsNullOrWhiteSpace(Tags) ? Array.Empty<string>() : Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void SetTags(String[] tags) => Tags = string.Join(",", tags);

    public String[] GetCapabilitiesArray() =>
        string.IsNullOrWhiteSpace(Capabilities) ? Array.Empty<string>() : Capabilities.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void SetCapabilities(String[] caps) => Capabilities = string.Join(",", caps);

    public String[] GetSameAsArray() =>
        string.IsNullOrWhiteSpace(SameAsLinks) ? Array.Empty<string>() : SameAsLinks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void SetSameAs(String[] urls) => SameAsLinks = string.Join(",", urls);
}
