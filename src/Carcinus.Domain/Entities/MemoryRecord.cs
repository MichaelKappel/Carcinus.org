using System.Security.Cryptography;
using System.Text;

namespace Carcinus.Domain.Entities;

/// <summary>
/// A versioned, checksummed memory record for AI agent continuity.
/// Supports long-term factual memory, short-term project state,
/// preferences, source documents, and agent instructions.
/// </summary>
public sealed class MemoryRecord
{
    public Guid MemoryId { get; set; }
    public string MemoryType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string? Tags { get; set; }
    public string? Source { get; set; }
    public Double Confidence { get; set; } = 1.0;
    public Boolean IsPublic { get; set; }
    public Boolean IsApproved { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime ModifiedUtc { get; set; }
    public Guid? SupersedesMemoryId { get; set; }
    public string Checksum { get; set; } = string.Empty;

    public static string ComputeChecksum(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content ?? string.Empty)));

    public string[] GetTagsArray() =>
        string.IsNullOrWhiteSpace(Tags) ? [] : Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void SetTags(string[] tags) => Tags = string.Join(",", tags);
}
