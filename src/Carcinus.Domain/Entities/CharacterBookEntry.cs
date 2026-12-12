namespace Carcinus.Domain.Entities;

/// <summary>Represents an entry in a Character Book (world book / lore book) for a persona.</summary>
public sealed class CharacterBookEntry
{
    public Guid EntryId { get; set; }
    public Guid PersonaId { get; set; }
    public string Keys { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Boolean Enabled { get; set; } = true;
    public Int32 InsertionOrder { get; set; }
    public Int32 Priority { get; set; }
    public Boolean Selective { get; set; }
    public Boolean Constant { get; set; }
    public string? Extensions { get; set; }

    public String[] GetKeysArray() =>
        string.IsNullOrWhiteSpace(Keys) ? Array.Empty<string>() : Keys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void SetKeys(String[] keys) => Keys = string.Join(",", keys);
}
