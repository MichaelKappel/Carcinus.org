using System.Text.Json;

namespace Carcinus.Web;

public sealed record PublicReleaseEntry(string Version, string Title, string Summary);

/// <summary>Reviewed public release notes, embedded in the running assembly. No SQL or external requests.</summary>
public static class PublicReleaseHistory
{
    public static IReadOnlyList<PublicReleaseEntry> Entries { get; } = Load();
    public static bool MatchesRunningVersion => Entries.Count > 0 &&
        string.Equals(Entries[0].Version, SiteRelease.Version, StringComparison.Ordinal);

    private static IReadOnlyList<PublicReleaseEntry> Load()
    {
        using Stream? stream = typeof(PublicReleaseHistory).Assembly.GetManifestResourceStream("Carcinus.Web.PublicReleaseHistory.json");
        if (stream is null) return Array.Empty<PublicReleaseEntry>();
        try
        {
            PublicReleaseEntry[]? entries = JsonSerializer.Deserialize<PublicReleaseEntry[]>(stream);
            return Array.AsReadOnly(entries ?? Array.Empty<PublicReleaseEntry>());
        }
        catch (JsonException)
        {
            // A missing or malformed packaged history must not hide the actual assembly version.
            return Array.Empty<PublicReleaseEntry>();
        }
    }
}
