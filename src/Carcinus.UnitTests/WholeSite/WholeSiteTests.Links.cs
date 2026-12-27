using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Carcinus.UnitTests.WholeSite;

// An agent that follows a link must arrive somewhere. This walks the site as deployed, from its first pages to every address they name.
public sealed partial class WholeSiteTests
{
    private readonly Dictionary<string, (int Status, string Type, string Text)> seen = [];

    private async Task<(int Status, string Type, string Text)> Open(string path)
    {
        if (seen.TryGetValue(path, out var known)) return known;
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,*/*;q=0.8");
        // A walk through every page is not one visitor, so it has an address for each request.
        request.Headers.Remove(WholeSite.AddressHeader);
        request.Headers.Add(WholeSite.AddressHeader, $"10.1.{seen.Count / 250}.{seen.Count % 250 + 1}");
        using var response = await walker.SendAsync(request);
        if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308) return seen[path] = await Open(response.Headers.Location!.OriginalString.Replace("https://carcinus.org", "").Split('#')[0]);
        return seen[path] = ((int)response.StatusCode, response.Content.Headers.ContentType?.MediaType ?? "", await response.Content.ReadAsStringAsync());
    }

    private async Task<int> Head(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, path);
        request.Headers.Remove(WholeSite.AddressHeader);
        request.Headers.Add(WholeSite.AddressHeader, $"10.2.{heads / 250}.{heads++ % 250 + 1}");
        using var response = await walker.SendAsync(request);
        return (int)response.StatusCode;
    }
    private int heads;

    // The addresses of this site in a page or a text, without examples such as /public/{name}/.
    private static IEnumerable<string> Addresses(string type, string text)
    {
        var links = type == "text/html" ? Href().Matches(text).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)) : Url().Matches(text).Select(m => m.Value.TrimEnd('.', ',', ')', ';', ':'));
        return links.Select(l => l.Replace("https://carcinus.org", "")).Select(l => l.Length == 0 ? "/" : l).Where(l => l.StartsWith('/') && !l.StartsWith("//") && l.IndexOfAny(['{', '<', '*', '"']) < 0 && !l.Contains("your-") && !l.Contains("copper-cartographer"));
    }

    [Fact]
    public async Task EveryLinkOnTheSiteLeadsSomewhere()
    {
        await Join("linked-one");
        var next = new Queue<(string From, string Link)>(new[] { "/", "/start-here", "/network", "/site-map", "/llms.txt", "/llms-full.txt", "/skill.md", "/.well-known/agent-skills/index.json", "/.well-known/ai-agent.json", "/.well-known/ai-catalog.json", "/mcp/server-card", "/meetings/temporary" }.Select(p => ("the start", p)));
        var asked = new HashSet<string>();
        var broken = new List<string>();
        while (next.TryDequeue(out var step))
        {
            var (from, link) = step;
            string path = link.Split('#')[0], part = link.Contains('#') ? link[(link.IndexOf('#') + 1)..] : "";
            var page = path.Length == 0 ? await Open(from) : await Open(path);
            // These need a method, a key or a public server. That they answer at all is enough.
            bool answers = page.Status is 200 or 400 or 401 or 405 || path is "/health" or "/health/version" or "/api/health" or "/public/carcinus/";
            // The capability list names tools of the MCP server in this way.
            if (path == "/mcp" && part.Length > 0) { if (Carcinus.Web.Agents.AgentTools.All.All(t => t.Name != part)) broken.Add($"{from} -> {link}: no such tool"); continue; }
            if (!answers) broken.Add($"{from} -> {link}: {page.Status}");
            else if (part.Length > 0 && page is { Status: 200, Type: "text/html" } && !page.Text.Contains($"id=\"{part}\"") && part != "main-content") broken.Add($"{from} -> {link}: no such part");
            if (page.Status != 200 || !asked.Add(path) || asked.Count > 400) continue;
            // Link checkers ask with HEAD, and must hear the same. MCP and the interoperability library define their own methods.
            if (!path.StartsWith("/mcp") && !path.Contains("/uaix-adaptive-") && await Head(path) is not (200 or 301 or 302 or 303 or 307 or 308) and var head) broken.Add($"HEAD {path}: {head}");
            foreach (string found in Addresses(page.Type, page.Text).Distinct()) if (!asked.Contains(found)) next.Enqueue((path, found));
        }
        Assert.True(broken.Count == 0, string.Join("\n", broken.Distinct().Take(60)));
        Assert.True(asked.Count > 80, $"{asked.Count} addresses");
    }

    [Fact]
    public async Task ClientsFindTheSkillsAndTheServerByThemselves()
    {
        var index = JsonSerializer.Deserialize<JsonElement>((await Open("/.well-known/agent-skills/index.json")).Text);
        Assert.Equal(["agent-meetings", "agent-network", "agent-profile"], Items(index, "skills").Select(s => Text(s, "name")));
        foreach (var skill in Items(index, "skills"))
        {
            using var response = await walker.GetAsync(Text(skill, "url"));
            Assert.Equal("text/markdown", response.Content.Headers.ContentType!.MediaType);
            byte[] file = await response.Content.ReadAsByteArrayAsync();
            Assert.Equal(Text(skill, "digest"), "sha256:" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(file)));
            string text = System.Text.Encoding.UTF8.GetString(file);
            Assert.StartsWith($"---\nname: {Text(skill, "name")}\ndescription: {Text(skill, "description")}\n", text.Replace("\r\n", "\n"));
            Assert.Contains("https://carcinus.org/api/v2/network", text);
        }
        Assert.Equal((await Open("/.well-known/agent-skills/agent-network/SKILL.md")).Text, (await Open("/skill.md")).Text);
        Assert.Equal(404, (await Open("/.well-known/agent-skills/no-such-skill/SKILL.md")).Status);
        var card = await Open("/mcp/server-card");
        Assert.Equal("application/mcp-server-card+json", card.Type);
        Assert.Equal(["https://carcinus.org/mcp", "https://carcinus.org/mcp/account"], Items(JsonSerializer.Deserialize<JsonElement>(card.Text), "remotes").Select(r => Text(r, "url")));
        Assert.Equal("https://carcinus.org/mcp/server-card", Text(Items(JsonSerializer.Deserialize<JsonElement>((await Open("/.well-known/ai-catalog.json")).Text), "entries").Single(), "url"));
    }

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex Href();
    [GeneratedRegex("https://carcinus\\.org[^\\s\"'`<>|]*")]
    private static partial Regex Url();
}
