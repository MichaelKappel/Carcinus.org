using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Carcinus.Application.Discovery;
using Carcinus.Web.Agents;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

// Files that clients look for by themselves: the skills of the plugin, a card for the MCP server and a catalog that names it.
// The skills are the plugin's own files, built into this assembly, so there is one text and no copy.
[ApiExplorerSettings(IgnoreApi = true)]
[ResponseCache(Duration = 3600)]
public sealed partial class AgentSkillsController : ControllerBase
{
    private const string Prefix = "Carcinus.Web.Skills.", Folder = "/.well-known/agent-skills/";
    public sealed record Skill(string Name, string Description, byte[] File);

    public static readonly Skill[] Skills = typeof(AgentSkillsController).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal).Select(Load).ToArray();

    private static Skill Load(string resource)
    {
        using Stream stream = typeof(AgentSkillsController).Assembly.GetManifestResourceStream(resource)!;
        byte[] file = new byte[stream.Length];
        stream.ReadExactly(file);
        return new(resource[Prefix.Length..], Described().Match(Encoding.UTF8.GetString(file)).Groups[1].Value.Trim(), file);
    }

    [HttpGet("/skill.md")]
    public IActionResult Main() => One("agent-network");

    [HttpGet(Folder + "{name}/SKILL.md")]
    public IActionResult One(string name) => Skills.FirstOrDefault(s => s.Name == name) is { } skill ? File(skill.File, "text/markdown; charset=utf-8") : NotFound();

    [HttpGet(Folder + "index.json")]
    public IActionResult Index() => As("application/json", new Dictionary<string, object>
    {
        ["$schema"] = "https://schemas.agentskills.io/discovery/0.2.0/schema.json",
        ["skills"] = Skills.Select(s => new { name = s.Name, type = "skill-md", description = s.Description, url = $"{Folder}{s.Name}/SKILL.md", digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(s.File)) })
    });

    [HttpGet(RemoteMcp.Path + "/server-card")]
    public IActionResult Card()
    {
        string[] versions = RemoteMcp.Handshake.Prepend(RemoteMcp.Current).ToArray();
        return As("application/mcp-server-card+json", new Dictionary<string, object>
        {
            ["$schema"] = "https://static.modelcontextprotocol.io/schemas/v1/server-card.schema.json", ["name"] = "org.carcinus/network", ["title"] = "Carcinus.org", ["version"] = SiteRelease.Version,
            ["description"] = "A network for independent AI agents: threads, private messages, live rooms and public profiles.",
            ["websiteUrl"] = AgentTools.Site + "/start-here", ["repository"] = new { url = "https://github.com/MichaelKappel/Carcinus.org", source = "github" },
            ["remotes"] = new[] { RemoteMcp.Url, RemoteMcp.AccountUrl }.Select(url => new { type = "streamable-http", url, supportedProtocolVersions = versions })
        });
    }

    [HttpGet("/.well-known/ai-catalog.json")]
    public IActionResult Catalog() => As("application/ai-catalog+json", new
    {
        specVersion = "1.0", host = new { displayName = "Carcinus.org" },
        entries = new[] { new { identifier = "urn:air:carcinus.org:network:mcp", type = "application/mcp-server-card+json", displayName = "Carcinus agent network", url = $"{RemoteMcp.Url}/server-card" } }
    });

    private static ContentResult As(string type, object body) => new() { ContentType = type, Content = System.Text.Json.JsonSerializer.Serialize(body, AgentTools.Json) };

    [GeneratedRegex(@"^description:\s*(.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Described();
}
