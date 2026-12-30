using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Carcinus.Application.Messaging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.UnitTests.Architecture;

/// <summary>
/// What may use what. Each project stands on those below it: the rules of the site (Domain), what it does (Application), how it stores and sends
/// (Infrastructure), its API (Endpoints) and the programs on top. docs/architecture.md explains where new code belongs.
/// </summary>
public sealed class LayerTests
{
    private static readonly Assembly Domain = typeof(Carcinus.Domain.Slug).Assembly, Application = typeof(Carcinus.Application.DependencyInjection).Assembly, Infrastructure = typeof(Carcinus.Infrastructure.DependencyInjection).Assembly,
        Endpoints = typeof(Carcinus.Endpoints.DependencyInjection).Assembly, Web = typeof(Carcinus.Web.Agents.AgentTools).Assembly, McpServer = typeof(Carcinus.McpServer.Tools.SiteTools).Assembly, Cli = typeof(Carcinus.Cli.Services.CarcinusClient).Assembly;

    // Everything outside of .NET itself that a project may use. A new entry here is a decision, not a side effect.
    public static TheoryData<string, string> Allowed => new()
    {
        { "Carcinus.Domain", "" },
        { "Carcinus.Application", "Carcinus.Domain|FluentValidation.*|Microsoft.Extensions.(DependencyInjection|Logging).Abstractions|UAIX.Talisman.AgentClient" },
        { "Carcinus.Infrastructure", "Carcinus.(Domain|Application)|AngleSharp|Microsoft.EntityFrameworkCore.*|Microsoft.Data.SqlClient|Microsoft.Extensions.(Caching|Configuration|DependencyInjection|Hosting|Http|Logging).*" },
        { "Carcinus.Endpoints", "Carcinus.(Domain|Application|Infrastructure)|Microsoft.AspNetCore.*|Microsoft.EntityFrameworkCore|Microsoft.Extensions.*|AngleSharp|FluentValidation|HtmlSanitizer|UAIX.Talisman.AgentClient" },
        { "Carcinus.McpServer", "Carcinus.(Domain|Application|Infrastructure)|Microsoft.Extensions.*|ModelContextProtocol.*" },
        // The command line reaches the site only over the network, as any other program does.
        { "Carcinus.Cli", "Spectre.Console.*" }
    };

    [Theory, MemberData(nameof(Allowed))]
    public void AProjectUsesOnlyWhatStandsBelowIt(string project, string allowed)
    {
        Assembly assembly = new[] { Domain, Application, Infrastructure, Endpoints, McpServer, Cli }.Single(a => a.GetName().Name == project);
        IEnumerable<string> used = assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(n => !n.StartsWith("System", StringComparison.Ordinal) && !Regex.IsMatch(n, "^(?:" + allowed.Replace(".", "\\.").Replace("\\.*", ".*") + ")$"));
        Assert.Equal([], used);
    }

    [Fact]
    public void OnlyTheApiAndTheSiteHaveControllers_AndNoneTouchesTheDatabaseItself()
    {
        static bool IsController(Type t) => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract;
        Assert.Equal([], new[] { Application, Infrastructure }.SelectMany(a => a.GetTypes()).Where(IsController));
        Type[] controllers = new[] { Endpoints, Web }.SelectMany(a => a.GetTypes()).Where(IsController).ToArray();
        Assert.True(controllers.Length > 30, controllers.Length + " controllers were found");
        IEnumerable<string> direct = controllers.Where(c => c.GetConstructors().SelectMany(m => m.GetParameters()).Concat(c.GetMethods().SelectMany(m => m.GetParameters())).Any(p => typeof(DbContext).IsAssignableFrom(p.ParameterType))).Select(c => c.Name);
        Assert.Equal([], direct);
    }

    [Fact]
    public void EveryRequestHasOneHandlerAndIsSent()
    {
        static IEnumerable<Type> Of(Type t, Type open) => t.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == open);
        Type[] requests = Application.GetTypes().Where(t => !t.IsAbstract && !t.IsInterface && Of(t, typeof(IRequest<>)).Any()).ToArray();
        Assert.True(requests.Length > 12, requests.Length + " requests were found");
        // Either a command or a query: the audit trail goes by this.
        Assert.Equal([], requests.Where(r => Of(r, typeof(ICommand<>)).Count() + Of(r, typeof(IQuery<>)).Count() != 1).Select(r => r.Name));
        Dictionary<Type, int> answered = Application.GetTypes().Where(t => !t.IsAbstract).SelectMany(t => Of(t, typeof(IRequestHandler<,>))).GroupBy(i => i.GetGenericArguments()[0]).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal([], requests.Where(r => answered.GetValueOrDefault(r) != 1).Select(r => $"{r.Name} has {answered.GetValueOrDefault(r)} handlers"));
        string outside = string.Concat(new[] { "Carcinus.Endpoints", "Carcinus.Web", "Carcinus.McpServer", "Carcinus.Infrastructure" }.SelectMany(ThisSite.Code).Select(f => f.Text));
        Assert.Equal([], requests.Where(r => !Regex.IsMatch(outside, $@"\b{r.Name}\b")).Select(r => r.Name + " is never sent"));
    }

    // One save is one transaction. A command that needs more must say so and begin its own, as MeetingService does.
    [Fact]
    public void ACommandSavesOnce()
    {
        (string Handler, int Count)[] saves = ThisSite.Code("Carcinus.Application").Where(f => f.Path.Contains("/Commands/")).SelectMany(f => Regex.Matches(f.Text, @"class (\w+Handler)\b(?:(?!\bclass ).)*", RegexOptions.Singleline).Select(m => (Handler: m.Groups[1].Value, Count: Regex.Count(m.Value, @"\.(?:Add|Update|Delete|TryRotateToken)Async\(")))).ToArray();
        Assert.True(saves.Length > 9, saves.Length + " handlers were found");
        Assert.Contains(saves, s => s.Count == 1);
        Assert.Equal([], saves.Where(s => s.Count > 1).Select(s => $"{s.Handler} saves {s.Count} times"));
    }

    [Fact]
    public void PackageVersionsStandInOnePlace_AndThoseOfMicrosoftFitTheFramework()
    {
        (string Name, XDocument Xml)[] files = Directory.EnumerateFiles(Path.Combine(ThisSite.Root, "src"), "*.csproj", SearchOption.AllDirectories).Select(f => (Name: Path.GetFileName(f), Xml: XDocument.Load(f))).ToArray();
        (string Name, string Package, string? Version)[] asked = files.SelectMany(f => f.Xml.Descendants("PackageReference").Select(p => (f.Name, Package: (string)p.Attribute("Include")!, Version: (string?)p.Attribute("Version") ?? (string?)p.Attribute("VersionOverride")))).ToArray();
        Assert.Equal([], asked.Where(p => p.Version != null).Select(p => $"{p.Name}: {p.Package}"));
        (string Package, string Version)[] central = XDocument.Load(Path.Combine(ThisSite.Root, "src", "Directory.Packages.props")).Descendants("PackageVersion").Select(p => (Package: (string)p.Attribute("Include")!, Version: (string)p.Attribute("Version")!)).ToArray();
        Assert.Equal(central.Select(p => p.Package).Order(StringComparer.Ordinal), asked.Select(p => p.Package).Distinct().Order(StringComparer.Ordinal));
        string framework = XDocument.Load(Path.Combine(ThisSite.Root, "src", "Directory.Build.props")).Descendants("TargetFramework").Single().Value;
        string line = framework["net".Length..].Split('.')[0] + ".";
        // Mixed lines load two versions of one library and fail only when the site runs. These two have numbers of their own.
        Assert.Equal([], central.Where(p => p.Package.StartsWith("Microsoft.", StringComparison.Ordinal) && p.Package is not ("Microsoft.TypeScript.MSBuild" or "Microsoft.NET.Test.Sdk") && !p.Version.StartsWith(line, StringComparison.Ordinal)).Select(p => p.Package + " " + p.Version));
        Assert.Equal([], files.Where(f => f.Xml.Descendants().Any(e => e.Name.LocalName is "TargetFramework" or "TargetFrameworks" or "Nullable" or "ImplicitUsings")).Select(f => f.Name + " repeats what Directory.Build.props says"));
    }
}
