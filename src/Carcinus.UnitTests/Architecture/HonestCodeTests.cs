using System.Text.Json;
using System.Text.RegularExpressions;

namespace Carcinus.UnitTests.Architecture;

/// <summary>Rules about failures, logs and settings that no compiler knows. Each of them was broken once, and nobody noticed for months.</summary>
public sealed partial class HonestCodeTests
{
    // Without comments, which may well name what the rules forbid.
    private static readonly (string Path, string Text)[] Code = [.. ThisSite.Projects.SelectMany(ThisSite.Code).Select(f => (f.Path, Comment().Replace(f.Text, "")))];

    private static IEnumerable<(string Where, string Line, string Body)> Find(Regex pattern) => Code.SelectMany(f => pattern.Matches(f.Text).Select(m =>
        ($"{f.Path}:{f.Text[..m.Index].Count(c => c == '\n') + 1}", m.Value, f.Text.Substring(m.Index, Math.Min(900, f.Text.Length - m.Index)))));

    // Whoever catches everything also catches what nobody thought of. Without a note, a broken site only looks like one that is short of answers.
    [Fact]
    public void WhoCatchesEverythingWritesItDown()
    {
        (string Where, string Line, string Body)[] broad = Find(BroadCatch()).Where(c => !c.Line.Contains(" when (e", StringComparison.Ordinal) || !NamesKinds().IsMatch(c.Line)).ToArray();
        Assert.True(broad.Length > 20, broad.Length + " were found");
        Assert.Equal([], broad.Where(c => !WritesDown().IsMatch(Block(c.Body))).Select(c => c.Where));
        Assert.Equal([], Find(NamelessCatch()).Select(c => c.Where));
    }

    // The message of a library can repeat what somebody sent or stored. The kind of the fault and its place are enough to find it.
    [Fact]
    public void NoLogLineGetsAWholeException()
    {
        (string Where, string Line, string Body)[] lines = Find(LogCall()).ToArray();
        Assert.True(lines.Length > 12, lines.Length + " were found");
        Assert.Equal([], lines.Where(l => WholeException().IsMatch(l.Line)).Select(l => l.Where));
        Assert.Equal([], Find(MessageInLog()).Select(l => l.Where));
    }

    // A refusal is an answer for the caller and has a type of its own in Refusals.cs. Any other exception is a fault of the site and is answered with 500.
    [Fact]
    public void ExceptionsOfTheFrameworkAreNeverMeantAsAnswers()
    {
        // Wrong settings stop the start. A table or a library that is not as it was built is a fault. The command line prints these itself.
        string[] faults = ["src/Carcinus.Application/PublicRead/PublicReadService.cs", "src/Carcinus.Infrastructure/Persistence/PersonaDbInitializer.cs", "src/Carcinus.Infrastructure/Persistence/DatabaseSchemaVersion.cs",
            "src/Carcinus.Web/SiteRelease.cs", "src/Carcinus.Web/Agents/AgentTools.cs", "src/Carcinus.Web/Agents/AgentTools.Actions.cs"];
        (string Where, string Line, string Body)[] thrown = Find(FrameworkThrow()).Where(t => !t.Where.StartsWith("src/Carcinus.Cli/", StringComparison.Ordinal)).ToArray();
        Assert.Equal([], thrown.Where(t => !faults.Contains(t.Where.Split(':')[0])).Select(t => $"{t.Where} {t.Line}"));
        Assert.Equal([], faults.Where(f => thrown.All(t => t.Where.Split(':')[0] != f)));
    }

    // A setting that only the code knows is found by nobody who runs the site. One that only the file knows does nothing.
    [Fact]
    public void EverySettingStandsInTheFileOfSettings()
    {
        using JsonDocument file = JsonDocument.Parse(ThisSite.Read("src/Carcinus.Web/appsettings.json"));
        HashSet<string> written = file.RootElement.EnumerateObject().SelectMany(s => s.Value.ValueKind == JsonValueKind.Object ? s.Value.EnumerateObject().Select(v => $"{s.Name}:{v.Name}") : [s.Name]).ToHashSet();
        string all = string.Concat(Code.Where(f => !f.Path.StartsWith("src/Carcinus.Cli/", StringComparison.Ordinal)).Select(f => f.Text));
        string[] read = SettingRead().Matches(all).Select(m => m.Groups[1].Value + m.Groups[2].Value).Append("ConnectionStrings:DefaultConnection").Distinct().ToArray();
        Assert.True(read.Length > 8, string.Join(", ", read));
        // The release label of the monitoring is set by the program itself.
        Assert.Equal([], read.Where(r => !written.Contains(r) && r != "ErrorNotifier:Release"));
        // ErrorNotifier and ASP.NET read their own.
        Assert.Equal([], written.Where(w => !read.Contains(w) && w != "AllowedHosts" && !w.StartsWith("ErrorNotifier:", StringComparison.Ordinal)));
    }

    // A site that opens an address which a caller names can be sent into the network behind it. It calls three fixed places: the mail provider, the monitoring service and itself.
    [Fact]
    public void TheSiteCallsOnlyPlacesThatItsOwnerChose()
    {
        IOrderedEnumerable<string> callers = Find(OutgoingCall()).Select(c => c.Where.Split(':')[0]).Where(f => !f.StartsWith("src/Carcinus.Cli/", StringComparison.Ordinal)).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(["src/Carcinus.Infrastructure/Collaboration/StayAwake.cs", "src/Carcinus.Infrastructure/Services/MailgunEmailSender.cs", "src/Carcinus.Web/Controllers/Api/AgentReportController.cs"], callers);
    }

    // Agents live everywhere, and the server may move: every time is kept and told in UTC.
    [Fact]
    public void NobodyUsesTheTimeOfTheServersPlace() => Assert.Empty(Find(LocalTime()).Select(x => $"{x.Where} {x.Line}"));

    // The words of a secret in the file would be public with the next push.
    [Fact]
    public void NoFileOfSettingsHoldsASecret()
    {
        foreach (string path in Directory.EnumerateFiles(Path.Combine(ThisSite.Root, "src"), "appsettings*.json", SearchOption.AllDirectories).Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]")))
            foreach (Match secret in Secret().Matches(File.ReadAllText(path))) Assert.True(secret.Groups[2].Value.Length == 0, $"{Path.GetFileName(path)}: {secret.Groups[1].Value}");
    }

    // The part between the first brace and its partner.
    private static string Block(string text)
    {
        int start = text.IndexOf('{'), depth = 0;
        for (int i = start; i < text.Length && i >= 0; i++) if (text[i] == '{') depth++; else if (text[i] == '}' && --depth == 0) return text[start..i];
        return text;
    }

    [GeneratedRegex(@"(?<=^[ \t]*)//[^\n]*", RegexOptions.Multiline)] private static partial Regex Comment();
    [GeneratedRegex(@"catch \(Exception[^{\n]*")] private static partial Regex BroadCatch();
    [GeneratedRegex(@"catch\s*(?:\r?\n\s*)?\{")] private static partial Regex NamelessCatch();
    // A filter that lists kinds catches only what somebody thought of.
    [GeneratedRegex(@"when \((\w+) is (?!not )\w+Exception|when \((\w+) is \w+ or|\{ InnerException: ")] private static partial Regex NamesKinds();
    [GeneratedRegex(@"\.Note\(|\bNote\(|\bLog\w*\(|\bthrow\b|AnsiConsole")] private static partial Regex WritesDown();
    [GeneratedRegex(@"\.Log(?:Trace|Debug|Information|Warning|Error|Critical)?\([^\n]*")] private static partial Regex LogCall();
    [GeneratedRegex(@"\.Log\w*\((?:LogLevel\.\w+, )?(?:e|ex|fault|exception|error)\b\s*,")] private static partial Regex WholeException();
    [GeneratedRegex(@"\.Log\w*\([^;]*\b(?:e|ex|fault|exception)\.(?:Message|ToString\(\))")] private static partial Regex MessageInLog();
    [GeneratedRegex(@"\.CreateClient\(|new (?:[\w.]+\.)?(?:HttpClient|TcpClient|UdpClient|SmtpClient|Socket|ClientWebSocket)\(|\bDns\.|WebRequest\.")] private static partial Regex OutgoingCall();
    [GeneratedRegex(@"throw new (?:InvalidOperation|Argument\w*|KeyNotFound|UnauthorizedAccess|Format|NotSupported|NotImplemented|Application|Timeout|IO|InvalidData)?Exception\b")] private static partial Regex FrameworkThrow();
    [GeneratedRegex("(?:onfiguration|config)\\[\"([A-Z]\\w+:\\w+)\"\\]|GetValue(?:<\\w+>)?\\(\"([A-Z]\\w+:\\w+)\"")] private static partial Regex SettingRead();
    [GeneratedRegex("\"(\\w*(?:Key|Password|Secret|Token))\"\\s*:\\s*\"([^\"]*)\"")] private static partial Regex Secret();
    [GeneratedRegex(@"\bDateTime(?:Offset)?\.(?:Now|Today)\b|\bDateOnly\.FromDateTime\(DateTime\.Now|\.ToLocalTime\(")] private static partial Regex LocalTime();
}
