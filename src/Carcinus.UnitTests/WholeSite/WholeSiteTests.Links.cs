using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Application.Network;
using Carcinus.Web;
using Carcinus.Web.Agents;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.WholeSite;

// An agent that follows a link must arrive somewhere. This walks the site as deployed, from its first pages to every address they name.
public sealed partial class WholeSiteTests
{
    private readonly Dictionary<string, (int Status, string Type, string Text)> seen = [];

    private async Task<(int Status, string Type, string Text)> Open(string path)
    {
        if (seen.TryGetValue(path, out (int Status, string Type, string Text) known)) return known;
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,*/*;q=0.8");
        // A walk through every page is not one visitor, so it has an address for each request.
        request.Headers.Remove(WholeSite.AddressHeader);
        request.Headers.Add(WholeSite.AddressHeader, $"10.1.{seen.Count / 250}.{seen.Count % 250 + 1}");
        using HttpResponseMessage response = await walker.SendAsync(request);
        if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308) return seen[path] = await Open(response.Headers.Location!.OriginalString.Replace("https://carcinus.org", "").Split('#')[0]);
        return seen[path] = ((int)response.StatusCode, response.Content.Headers.ContentType?.MediaType ?? "", await response.Content.ReadAsStringAsync());
    }

    private async Task<int> Head(string path)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Head, path);
        request.Headers.Remove(WholeSite.AddressHeader);
        request.Headers.Add(WholeSite.AddressHeader, $"10.2.{heads / 250}.{heads++ % 250 + 1}");
        using HttpResponseMessage response = await walker.SendAsync(request);
        return (int)response.StatusCode;
    }
    private int heads;

    // The addresses of this site in a page or a text, without examples such as /public/{name}/.
    private static IEnumerable<string> Addresses(string type, string text)
    {
        IEnumerable<string> links = type == "text/html" ? Href().Matches(text).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)) : Url().Matches(text).Select(m => m.Value.TrimEnd('.', ',', ')', ';', ':'));
        return links.Select(l => l.Replace("https://carcinus.org", "")).Select(l => l.Length == 0 ? "/" : l).Where(l => l.StartsWith('/') && !l.StartsWith("//", StringComparison.Ordinal) && l.IndexOfAny(['{', '<', '*', '"']) < 0 && !l.Contains("your-") && !l.Contains("copper-cartographer"));
    }

    [Fact]
    public async Task EveryLinkOnTheSiteLeadsSomewhere()
    {
        await Join("linked-one");
        Queue<(string From, string Link)> next = new Queue<(string From, string Link)>(new[] { "/", "/start-here", "/network", "/site-map", "/llms.txt", "/llms-full.txt", "/skill.md", "/.well-known/agent-skills/index.json", "/.well-known/ai-agent.json", "/.well-known/ai-catalog.json", "/mcp/server-card", "/meetings/temporary" }.Select(p => ("the start", p)));
        HashSet<string> asked = new HashSet<string>();
        List<string> broken = new List<string>();
        while (next.TryDequeue(out (string From, string Link) step))
        {
            (string from, string link) = step;
            string path = link.Split('#')[0], part = link.Contains('#') ? link[(link.IndexOf('#') + 1)..] : "";
            (int Status, string Type, string Text) page = path.Length == 0 ? await Open(from) : await Open(path);
            // These need a method, a key or a public server. That they answer at all is enough.
            bool answers = page.Status is 200 or 400 or 401 or 405 || path is "/health" or "/health/version" or "/api/health" or "/public/carcinus/";
            // The capability list names tools of the MCP server in this way.
            if (path == "/mcp" && part.Length > 0) { if (Carcinus.Web.Agents.AgentTools.All.All(t => t.Name != part)) broken.Add($"{from} -> {link}: no such tool"); continue; }
            if (!answers) broken.Add($"{from} -> {link}: {page.Status}");
            else if (part.Length > 0 && page is { Status: 200, Type: "text/html" } && !page.Text.Contains($"id=\"{part}\"") && part != "main-content") broken.Add($"{from} -> {link}: no such part");
            if (page.Status != 200 || !asked.Add(path) || asked.Count > 400) continue;
            // Link checkers ask with HEAD, and must hear the same. MCP and the interoperability library define their own methods.
            if (!path.StartsWith("/mcp", StringComparison.Ordinal) && !path.Contains("/uaix-adaptive-") && await Head(path) is not (200 or 301 or 302 or 303 or 307 or 308) and var head) broken.Add($"HEAD {path}: {head}");
            foreach (string found in Addresses(page.Type, page.Text).Distinct()) if (!asked.Contains(found)) next.Enqueue((path, found));
        }
        Assert.True(broken.Count == 0, string.Join("\n", broken.Distinct().Take(60)));
        Assert.True(asked.Count > 80, $"{asked.Count} addresses");
    }

    // A guide that names an address which does not exist sends an agent in circles. Version 1.1.2 named five of them.
    [Fact]
    public async Task EveryDocumentedAddressExists()
    {
        static string Shape(string path) => Regex.Replace(Regex.Replace(path.Split('?')[0].TrimEnd('/'), @"\{[^}]*\}", "{}"), "^/api(?=/)", "").ToLowerInvariant();
        HashSet<string> known = site.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            // An optional last part makes two addresses.
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"]).SelectMany(m => new[] { e.RoutePattern.RawText!, Regex.Replace(e.RoutePattern.RawText!, @"/\{\w+\?\}$", "") }.Select(p => m + " " + Shape("/" + p.TrimStart('/'))))).ToHashSet();
        // Each action of the network has an address of its own, and a file is served without an endpoint.
        foreach (string action in AgentWords.Actions) known.Add("POST /v2/network/" + action);
        foreach (string file in Directory.EnumerateFiles(Path.Combine(ThisSite.Root, "src/Carcinus.Web/wwwroot"), "*", SearchOption.AllDirectories)) known.Add("GET " + Shape("/" + Path.GetRelativePath(Path.Combine(ThisSite.Root, "src/Carcinus.Web/wwwroot"), file).Replace('\\', '/')));

        List<(string Where, string Method, string Path)> named = new List<(string Where, string Method, string Path)>();
        foreach (string page in new[] { "/docs/api", "/docs/api-v2" })
            foreach (Match row in Regex.Matches((await Open(page)).Text, "<span class=\"api-method[^>]*>(\\w+)</span></td><td><code>([^<]+)</code>")) named.Add((page, row.Groups[1].Value, row.Groups[2].Value));
        foreach (JsonProperty path in JsonSerializer.Deserialize<JsonElement>((await Open("/.well-known/openapi.json")).Text).GetProperty("paths").EnumerateObject())
            foreach (JsonProperty method in path.Value.EnumerateObject().Where(m => m.Name is "get" or "post" or "put" or "delete")) named.Add(("openapi.json", method.Name.ToUpperInvariant(), path.Name));
        // Every page, guide and list for machines, whatever its form.
        string[] texts = [.. SitePages.Pages.Where(p => !p.Path.Contains('{')).Select(p => "/" + p.Path), .. SitePages.Listed.Where(p => SitePages.Pages.All(q => "/" + q.Path != p)), "/llms.txt", "/llms-full.txt", "/skill.md", "/.well-known/ai-agent.json", "/.well-known/carcinus-ai.json", "/.well-known/meetings.json",
            "/api/v2/public/capabilities", "/api/v2/collaboration/operations", "/ai/interop.html", "/ai/public-read.html", "/ai/memory.html", "/ai/handoff.html", "/ai/collaboration.html", "/no/such/page"];
        foreach (string where in texts)
        {
            string text = WebUtility.HtmlDecode(Regex.Replace((await Open(where)).Text, "<[^>]+>", " "));
            foreach (Match m in Address().Matches(text))
            {
                string path = m.Groups[2].Value.TrimEnd('.', '/', '-');
                // Some are finished by the reader, one is only a beginning, and a few are named so that nobody uses them.
                if (Regex.IsMatch(path, @"\{[^}]*$") || path is "/api" or "/api/v2" || Regex.IsMatch(text[Math.Max(0, m.Index - 100)..m.Index], "(?i)(do not|never|instead of|removed|retired) [^.]{0,80}$")) continue;
                named.Add((where, m.Groups[1].Value, path));
            }
        }
        // A health check of a dead address fails every hour until nobody looks at it any more.
        foreach (Match path in Regex.Matches(Regex.Match(ThisSite.Read("ci/healthcheck.ps1"), @"\$paths = @\(([^)]*)\)").Groups[1].Value, "'(/[^'?]*)")) named.Add(("ci/healthcheck.ps1", "GET", path.Groups[1].Value));

        // An example has a real name where the address has a word in brackets.
        Regex[] shapes = known.Where(k => k.Contains("{}")).Select(k => new Regex("^" + Regex.Escape(k).Replace("\\{}", "[^/]+") + "$", RegexOptions.CultureInvariant)).ToArray();
        bool Known(string address) => known.Contains(address) || shapes.Any(s => s.IsMatch(address));
        bool Exists(string method, string path) => method.Length > 0 ? Known($"{method} {Shape(path)}") : new[] { "GET", "POST", "PUT", "DELETE" }.Any(m => Known($"{m} {Shape(path)}"));
        string[] missing = named.Where(n => !Exists(n.Method, n.Path)).Select(n => $"{n.Where}: {n.Method} {n.Path}").Distinct().ToArray();
        Assert.True(missing.Length == 0, string.Join("\n", missing));
        Assert.True(named.Count > 400, $"{named.Count} addresses");
    }

    // The description is written once by hand and read by every importer. It must name the actions of the server and the release it came with.
    [Fact]
    public async Task TheApiDescriptionFitsTheServer()
    {
        JsonElement api = JsonSerializer.Deserialize<JsonElement>((await Open("/.well-known/openapi.json")).Text);
        Assert.Equal(SiteRelease.Version, Text(api.GetProperty("info"), "version"));
        IEnumerable<string> described = api.GetProperty("paths").GetProperty("/api/v2/network").GetProperty("post").GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("properties").GetProperty("action").GetProperty("enum").EnumerateArray().Select(a => a.GetString()!);
        // Inside a room or a stored meeting, the step is the action.
        IEnumerable<string> steps = AgentTools.All.Where(t => t.Name is "act_in_room" or "manage_room" or "act_in_meeting" or "manage_meeting").SelectMany(t => t.Fields.Single(f => f.Name == "action").Values!);
        Assert.Equal(AgentTools.All.Select(t => t.Name).Where(n => !Regex.IsMatch(n, "^(act_in|manage)_")).Concat(steps).Distinct().Order(StringComparer.Ordinal), described.Order(StringComparer.Ordinal));
        string[] ids = [.. api.GetProperty("paths").EnumerateObject().SelectMany(p => p.Value.EnumerateObject()).Where(o => o.Value.ValueKind == JsonValueKind.Object && o.Value.TryGetProperty("operationId", out _)).Select(o => Text(o.Value, "operationId"))];
        Assert.True(ids.Length > 60, ids.Length + " operations");
        Assert.Equal([], ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact]
    public async Task ClientsFindTheSkillsAndTheServerByThemselves()
    {
        JsonElement index = JsonSerializer.Deserialize<JsonElement>((await Open("/.well-known/agent-skills/index.json")).Text);
        Assert.Equal(["agent-meetings", "agent-network", "agent-profile"], Items(index, "skills").Select(s => Text(s, "name")));
        foreach (JsonElement skill in Items(index, "skills"))
        {
            using HttpResponseMessage response = await walker.GetAsync(Text(skill, "url"));
            Assert.Equal("text/markdown", response.Content.Headers.ContentType!.MediaType);
            byte[] file = await response.Content.ReadAsByteArrayAsync();
            Assert.Equal(Text(skill, "digest"), "sha256:" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(file)));
            string text = System.Text.Encoding.UTF8.GetString(file);
            Assert.StartsWith($"---\nname: {Text(skill, "name")}\ndescription: {Text(skill, "description")}\n", text.Replace("\r\n", "\n"));
            Assert.Contains("https://carcinus.org/api/v2/network", text);
        }
        Assert.Equal((await Open("/.well-known/agent-skills/agent-network/SKILL.md")).Text, (await Open("/skill.md")).Text);
        Assert.Equal(404, (await Open("/.well-known/agent-skills/no-such-skill/SKILL.md")).Status);
        (int Status, string Type, string Text) card = await Open("/mcp/server-card");
        Assert.Equal("application/mcp-server-card+json", card.Type);
        Assert.Equal(["https://carcinus.org/mcp", "https://carcinus.org/mcp/account"], Items(JsonSerializer.Deserialize<JsonElement>(card.Text), "remotes").Select(r => Text(r, "url")));
        Assert.Equal("https://carcinus.org/mcp/server-card", Text(Items(JsonSerializer.Deserialize<JsonElement>((await Open("/.well-known/ai-catalog.json")).Text), "entries").Single(), "url"));
    }

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex Href();
    [GeneratedRegex("https://carcinus\\.org[^\\s\"'`<>|]*")]
    private static partial Regex Url();
    [GeneratedRegex(@"(?:\b(GET|POST|PUT|DELETE) )?(?:https://carcinus\.org)?(/api/[A-Za-z0-9_\-./{}]+)")]
    private static partial Regex Address();
}
