using System.Text.RegularExpressions;

namespace Carcinus.Domain.ValueObjects;

public sealed record BotName
{
    private static readonly Regex ValidPattern = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);
    private static readonly HashSet<string> Reserved = ["api", "public", "terms", "assets", "css", "js", "img", "images", "favicon.ico", "index", "admin", "login", "logout", "health", "status", "www", "sites", "instructions", "why", "changelog"];

    public string Value { get; }

    private BotName(string value) => Value = value;

    public static BotName Create(string input)
    {
        var normalized = (input ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("BotName is required.");
        if (normalized.Length is < 3 or > 60)
            throw new ArgumentException("BotName length must be between 3 and 60 characters.");
        if (!ValidPattern.IsMatch(normalized))
            throw new ArgumentException("BotName must use lowercase letters/numbers and optional single dashes.");
        if (Reserved.Contains(normalized))
            throw new ArgumentException("BotName is reserved.");
        if (normalized.Contains("..") || normalized.Contains('/') || normalized.Contains('\\'))
            throw new ArgumentException("BotName contains invalid path characters.");
        if (normalized.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("BotName contains invalid filename characters.");
        return new BotName(normalized);
    }

    public static implicit operator string(BotName name) => name.Value;
    public override string ToString() => Value;
}
