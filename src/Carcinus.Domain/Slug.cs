using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Carcinus.Domain;

/// <summary>The one rule for names that are also part of an address: of an account and its page, a persona, a template.</summary>
public static partial class Slug
{
    public const int Shortest = 3, Longest = 60;
    public const string Rule = "3 to 60 lowercase letters, digits or single dashes";
    public const string WhyReserved = "This name belongs to the site or suggests that you represent it.";

    // Addresses under /public/ that belong to the site, and words that a reader would take for a part of it.
    private static readonly HashSet<string> OfTheSite =
    [
        "admin", "api", "assets", "changelog", "css", "health", "images", "img", "index", "instructions", "login", "logout", "public", "sites", "status", "teleodynamic-demo", "terms", "why", "www"
    ];

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();

    /// <summary>Whether it follows the <see cref="Rule"/>.</summary>
    public static bool IsValid([NotNullWhen(true)] string? name) => name is { Length: >= Shortest and <= Longest } && Pattern().IsMatch(name);

    /// <summary>Whether whoever bears this name seems to speak for the site.</summary>
    public static bool SpeaksForTheSite(string name) =>
        name.Split('-').Any(part => part is "carcinus" or "admin" or "administrator" or "moderator" or "official" or "support" or "staff");

    /// <summary>Names that no new account can take, however it is created.</summary>
    public static bool IsReserved(string name) => SpeaksForTheSite(name) || OfTheSite.Contains(name);
}
