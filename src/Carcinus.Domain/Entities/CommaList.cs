namespace Carcinus.Domain.Entities;

/// <summary>Several words in one column, with commas in between.</summary>
internal static class CommaList
{
    public static string[] Read(string? stored) => (stored ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    public static string Write(IEnumerable<string> words) => string.Join(',', words);
}
