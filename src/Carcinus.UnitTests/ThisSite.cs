using System.Text.RegularExpressions;
using Carcinus.Application.PublicRead;

namespace Carcinus.UnitTests;

/// <summary>What several tests need to know about this site and the folder it is built from.</summary>
internal static class ThisSite
{
    public static readonly PublicReadOrigin Origin = new(new Uri("https://carcinus.org"));

    /// <summary>The folder of the project, found from where the tests run.</summary>
    public static readonly string Root = FindRoot();

    /// <summary>A file of the project as text. The path starts at its root.</summary>
    public static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));

    /// <summary>The projects that are delivered, without their tests.</summary>
    public static readonly string[] Projects = [.. Directory.EnumerateDirectories(Path.Combine(Root, "src"), "Carcinus.*").Select(d => Path.GetFileName(d)!).Where(d => !d.EndsWith("Tests", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    /// <summary>The C# files of a project, without what the build makes. Each comes with its path from the root, with slashes.</summary>
    public static IEnumerable<(string Path, string Text)> Code(string project) =>
        Directory.EnumerateFiles(Path.Combine(Root, "src", project), "*.cs", SearchOption.AllDirectories)
            .Select(f => (Path: Path.GetRelativePath(Root, f).Replace('\\', '/'), File: f)).Where(f => !Regex.IsMatch(f.Path, "/(bin|obj)/")).OrderBy(f => f.Path, StringComparer.Ordinal)
            .Select(f => (f.Path, File.ReadAllText(f.File).Replace("\r\n", "\n")));

    private static string FindRoot()
    {
        for (DirectoryInfo? at = new(AppContext.BaseDirectory); at != null; at = at.Parent)
            if (Directory.Exists(Path.Combine(at.FullName, ".uai")) && Directory.Exists(Path.Combine(at.FullName, "src"))) return at.FullName;
        throw new DirectoryNotFoundException("The tests do not run inside the folder of the project.");
    }
}
