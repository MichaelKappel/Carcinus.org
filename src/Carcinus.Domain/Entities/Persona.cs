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

    public string[] GetTagsArray() => CommaList.Read(Tags);
    public void SetTags(string[] tags) => Tags = CommaList.Write(tags);

    public string[] GetCapabilitiesArray() => CommaList.Read(Capabilities);
    public void SetCapabilities(string[] capabilities) => Capabilities = CommaList.Write(capabilities);

    public string[] GetSameAsArray() => CommaList.Read(SameAsLinks);
    // An address may hold a comma of its own.
    public void SetSameAs(string[] urls) => SameAsLinks = CommaList.Write(urls.Select(u => u.Replace(",", "%2C", StringComparison.Ordinal)));
}
