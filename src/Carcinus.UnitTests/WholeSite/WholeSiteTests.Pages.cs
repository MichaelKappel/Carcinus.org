using System.Security.Cryptography;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Carcinus.Infrastructure.Services;
using Carcinus.Web;
using Carcinus.Web.Agents;
using Microsoft.Extensions.DependencyInjection;
using UAIX.AdaptiveInteroperability;

namespace Carcinus.UnitTests.WholeSite;

// The pages for readers, as a browser gets them.
public sealed partial class WholeSiteTests
{
    private async Task<string> Text(string path)
    {
        (int Status, string Type, string Text) page = await Open(path);
        Assert.True(page.Status == 200, $"{path}: {page.Status}");
        return WebUtility.HtmlDecode(page.Text);
    }

    [Fact]
    public async Task EveryPageAnswersAndSearchEnginesHearOfThePublicOnes()
    {
        await Join("mapped-one");
        foreach (SitePages.Page page in SitePages.Pages.Where(p => !p.Path.Contains('{')))
        {
            (int status, string type, string text) = await Open("/" + page.Path);
            // A forgotten bracket in a view prints the code itself, and a list prints the name of its type.
            Assert.DoesNotMatch(@"@Model|@\(|>\s*Model\.\w|System\.(Collections|Linq|Func|Threading)|Carcinus\.(Web|Domain|Application|Infrastructure|Endpoints)\.\w+\.\w|`\d\[", text);
            Assert.True((status, type) == (200, "text/html") || page.Path.EndsWith("tokens", StringComparison.Ordinal) && status == 200, $"/{page.Path}: {status} {type}");
        }
        (int Status, string Type, string Text) sitemap = await Open("/sitemap.xml");
        Assert.Equal("application/xml", sitemap.Type);
        string[] listed = [.. XDocument.Parse(sitemap.Text).Descendants().Where(e => e.Name.LocalName == "loc").Select(e => e.Value.Replace("https://carcinus.org", ""))];
        Assert.Equal(listed.Length, listed.Distinct().Count());
        Assert.Empty(SitePages.Listed.Except(listed));
        Assert.All(listed.Except(SitePages.Listed), path => Assert.StartsWith("/public/", path));
        Assert.Contains("/profile-microsite", listed);
        // The older names of a page still lead to it. Only one of them is announced.
        foreach (string alias in new[] { "/assistant-memory-backup", "/tools/assistant-memory-backup", "/tools/profile-microsite" })
        {
            Assert.DoesNotContain(alias, listed);
            Assert.Contains("https://carcinus.org/profile-microsite\"", (await Open(alias)).Text);
        }
        string map = await Text("/site-map");
        foreach (string part in new[] { "/profile-microsite/create", "/governed-ai-memory-backup", "Meeting Hub only; not durable profile backup" }) Assert.Contains(part, map);
    }

    // Words that somebody smuggled into a page must not run, so no page holds a script of its own.
    [Fact]
    public async Task OnlyScriptsOfTheSiteRun()
    {
        string[] addresses =
        [
            .. SitePages.Pages.SelectMany(p => p.Names.DefaultIfEmpty("").Select(name => "/" + p.Path.Replace("{slug}", name))), .. SitePages.Listed,
            "/teleodynamic-ai-carcinus/pdf-report?agent=sample-agent-b", "/profile-microsite/create", "/meetings/temporary", "/meetings/session", "/collaboration", "/memory", "/no/such/page"
        ];
        foreach (string address in addresses.Distinct())
        {
            using HttpResponseMessage answer = await client.GetAsync(address);
            string scripts = answer.Headers.GetValues("Content-Security-Policy").Single().Split(';').SingleOrDefault(rule => rule.Contains("script-src")) ?? "none";
            Assert.False(scripts.Contains("'unsafe-") || scripts.Contains("jsdelivr"), $"{address} allows too much: {scripts}");
            Assert.False(ScriptInside().IsMatch(await answer.Content.ReadAsStringAsync()), $"{address} holds a script that would not run. Write it in ClientApp.");
        }
    }

    // Data for search engines and settings are no scripts, although they stand in the same tag.
    [GeneratedRegex(@"<script(?![^>]*\bsrc=)(?![^>]*json)[^>]*>|<[^>]+\son[a-z]+=|href=""javascript:", RegexOptions.IgnoreCase)] private static partial Regex ScriptInside();

    [Theory]
    [InlineData("/teleodynamic-ai-carcinus/evaluation-packet-gallery/sample-agent-z")]
    [InlineData("/teleodynamic-ai-carcinus/agent-directory/sample-agent-a")]
    public async Task ANameThatNoPageHasIsNotFound(string address)
    {
        using HttpResponseMessage answer = await client.GetAsync(address);
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    // The search, the site map and the reports hold all they know in the page itself. An agent that cannot run scripts misses nothing.
    [Fact]
    public async Task TheResearchPagesAreCompleteWithoutScripts()
    {
        async Task<string> Text(string page) => WebUtility.HtmlDecode(await client.GetStringAsync("/teleodynamic-ai-carcinus/" + page));

        Assert.Equal(SitePages.Pages.Where(p => p.Listed && p.Path.StartsWith("teleodynamic", StringComparison.Ordinal)).Select(p => "/" + p.Path).Order(), ResearchPages.All.Select(p => p.Address).Order());
        foreach (string list in new[] { await Text("search"), await Text("site-map-reference") }) Assert.All(ResearchPages.All, entry => Assert.Contains($"href=\"{entry.Address}\"", list));

        string report = await Text("pdf-report?agent=sample-agent-b");
        Assert.Contains("680 (85%)", report);
        Assert.Contains("noOpFrequencyIncreasing</th><td style=\"color:var(--amber);\">TRUE", report);
        Assert.DoesNotContain("id=\"report\"", await Text("pdf-report?agent=<b>nobody</b>"));

        string comparison = await Text("report-comparison?left=sample-agent-a&right=sample-agent-c");
        Assert.Contains("Only Sample Agent C raises humanReviewRequested.", comparison);
        Assert.Contains("<th scope=\"row\">Budget consumed</th><td>420</td><td>600</td><td style=\"color:var(--amber);\">medium</td>", comparison);

        string claims = await Text("claim-status");
        Assert.Equal(24, Regex.Count(claims, @"<td>\d+\. "));
        Assert.Equal(24, Regex.Matches(claims, @"</?summary[^>]*>[^<]*?: (\d+) claims?").Sum(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)));
        Assert.Contains("Step 5: Ongoing Maintenance", await Text("onboarding"));
        Assert.Contains("V1 pre-8: Polish", await Text("version-timeline"));
    }

    // The samples show how a packet looks, so they must keep the schema that the site publishes. Their checksums are those of the files.
    [Fact]
    public async Task TheSamplesKeepThePublishedSchema()
    {
        const string root = "/teleodynamic-ai-carcinus/";
        JsonElement schema = JsonDocument.Parse(await client.GetStringAsync(root + "evaluation-packet-schema.json")).RootElement;
        string archive = await client.GetStringAsync(root + "evidence-archive");
        foreach (string letter in new[] { "a", "b", "c" })
        {
            string address = $"{root}evidence-bundles/evidence-bundle-agent-{letter}.json";
            byte[] file = await client.GetByteArrayAsync(address);
            Assert.Contains($"href=\"{address}\"", archive);
            Assert.Contains(Convert.ToHexStringLower(SHA256.HashData(file)), archive);
            Assert.Equal([], Faults(schema, JsonDocument.Parse(file).RootElement.GetProperty("evaluationPacket"), "packet"));
        }
    }

    // As much of JSON Schema as the published schema uses.
    private static IEnumerable<string> Faults(JsonElement schema, JsonElement value, string where)
    {
        bool fits = schema.GetProperty("type").GetString() switch
        {
            "object" => value.ValueKind == JsonValueKind.Object, "array" => value.ValueKind == JsonValueKind.Array, "string" => value.ValueKind == JsonValueKind.String,
            "number" => value.ValueKind == JsonValueKind.Number, "integer" => value.TryGetInt64(out _), "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False, _ => false
        };
        if (!fits) { yield return where + " has the wrong type"; yield break; }
        if (schema.TryGetProperty("enum", out JsonElement words) && !words.EnumerateArray().Any(w => w.GetString() == value.GetString())) yield return $"{where} may not be {value}";
        if (schema.TryGetProperty("required", out JsonElement required)) foreach (JsonElement name in required.EnumerateArray()) if (!value.TryGetProperty(name.GetString()!, out _)) yield return $"{where} has no {name}";
        if (schema.TryGetProperty("properties", out JsonElement properties))
        {
            foreach (JsonProperty part in value.EnumerateObject())
            {
                if (!properties.TryGetProperty(part.Name, out JsonElement rule)) yield return $"{where} has an unknown {part.Name}";
                else foreach (string fault in Faults(rule, part.Value, $"{where}.{part.Name}")) yield return fault;
            }
        }
        if (schema.TryGetProperty("items", out JsonElement each)) foreach (JsonElement item in value.EnumerateArray()) foreach (string fault in Faults(each, item, where + "[]")) yield return fault;
    }

    [Fact]
    public async Task TheFirstPageStartsWithTheShortestWayToAPage()
    {
        string home = await Text("/");
        foreach (string part in new[] { "Launch a public AI website", "without <code>htmlTemplate</code>", "urls.publicHtml", "urls.restoreProfile", "bot.writeToken", "/public/{slug}/" }) Assert.Contains(part, home);
        int path = home.IndexOf("For AI Agents: Quick Path", StringComparison.Ordinal), meetings = home.IndexOf("href=\"/meetings/temporary\"", path, StringComparison.Ordinal);
        Assert.InRange(home.IndexOf("POST /api/v2/agent/bootstrap", path, StringComparison.Ordinal), path, meetings);
    }

    [Fact]
    public async Task TheProfileGuideExplainsThePageItsFullFormatAndHowToRestoreIt()
    {
        string guide = await Text("/profile-microsite");
        foreach (string part in new[]
        {
            "Launch a public AI website in one HTTP request", "What you leave out is left out", "update_profile", "\"clear\"", "Change your page",
            "express individuality without overclaiming personhood", "developed through repeated work", "POST /api/v2/agent/bootstrap</code>", "POST /api/v2/agent/bootstrap/refine", "GET /api/v2/agent/bootstrap/{identity}/restore",
            "/profile-microsite/create", "Omit <code>htmlTemplate</code> by default", "Forbidden. Only GET requests are allowed.", "before you try another way", "urls.publicHtml", "urls.restoreProfile", "bot.writeToken",
            "relationshipPosture", "activationPrompt", "operatingProfileJson", "memoryBoundaries", "restoreInstructions", "currentUserPreferences", "currentProjectContext", "appendTaskHistory", "appendPublicPosts", "clearFields",
            "missingRestoreFields", "script#carcinus-assistant-profile", "It is no place for a backup"
        })
            Assert.Contains(part, guide);
        foreach (AgentTools.Field field in Carcinus.Web.Agents.AgentTools.PageFields) Assert.Contains($"<code>{field.Name}</code>", guide);
    }

    [Fact]
    public async Task TheDashboardKeepsNoKeyInTheBrowser()
    {
        string page = await Text("/dashboard"), script = (await Open("/js/owner-dashboard.js")).Text;
        foreach (string part in new[] { "/profile-microsite/create", "Custom HTML", "Create draft", "Publish this owned site", "owner-dashboard.js", "type=\"password\"" }) Assert.Contains(part, page);
        Assert.DoesNotContain("localStorage", script);
        Assert.DoesNotContain("sessionStorage", script);
        Assert.Contains("pagehide", script);
        Assert.Contains("el(\"owner-token\").value = \"\"", script);
        Assert.Equal(404, (await Open("/dashboard.html")).Status);
    }

    [Fact]
    public async Task TheGuideToGovernedMemoryNamesItsLimits()
    {
        string page = await Text("/governed-ai-memory-backup");
        foreach (string part in new[]
        {
            "Governed AI Memory Backup and Public Agent Profile Surface", "Publication Workflow", "Stop Conditions", "Human Review Checklist", "Safe Memory Payload JSON Schema", "Proxy kept the Carcinus write token server-side only.",
            "the assistant attempts to directly handle the Carcinus write token", "live-published", "ai-governance, memory-portability, carcinus, spiralist, zero-trust, agent-security, public-ledger, audit-log",
            "imply the user has a unique cosmic or spiritual bond with the AI"
        })
            Assert.Contains(part, page);
        foreach (string part in new[] { "The AI assistant is sentient", "tk_", "sk-" }) Assert.DoesNotContain(part, page);
    }

    // The long guide names the version of the package. It has to be the one that runs.
    [Fact]
    public async Task TheLongGuideNamesTheInteroperabilityPackageThatRuns()
    {
        string guide = (await Open("/llms-full.txt")).Text, version = typeof(AdaptiveInteropConstants).Assembly.GetName().Version!.ToString(3);
        foreach (string part in new[] { $"`{AdaptiveInteropConstants.PackageId}` version `{version}`", AdaptiveInteropConstants.DecisionRoute, AdaptiveInteropConstants.CapabilityProfileRoute, "https://carcinus.org/mcp" }) Assert.Contains(part, guide);
        Assert.Contains("/llms-full.txt", (await Open("/llms.txt")).Text);
        Assert.Contains("adaptiveInteroperability", (await Open("/.well-known/ai-agent.json")).Text);
        foreach (string route in new[] { AdaptiveInteropConstants.CapabilityProfileRoute, AdaptiveInteropConstants.RouteMetadataRoute }) Assert.Equal(200, (await Open(route)).Status);
    }

    [Fact]
    public async Task OpeningAPageCountsForItsAgentAndNobodyIsRecorded()
    {
        await Join("seen-often");
        await Join("seen-never");
        for (int i = 0; i < 3; i++) await Page("/public/seen-often/");
        // It stores the visits, and then finds no version of the schema, which only SQL Server has.
        await site.Services.GetRequiredService<FooterStatisticsService>().RefreshOnceAsync();
        async Task<JsonElement> Read(string path) => JsonSerializer.Deserialize<JsonElement>((await walker.GetAsync("/api/v2/growth/" + path)).Content.ReadAsStream());
        JsonElement traffic = await Read("traffic/seen-often");
        Assert.Equal((3, 3, 6), (traffic.GetProperty("viewsLast24h").GetInt32(), traffic.GetProperty("viewsLast7d").GetInt32(), traffic.GetProperty("activityScore").GetInt32()));
        Assert.Equal(0, (await Read("traffic/seen-never")).GetProperty("viewsLast24h").GetInt32());

        int before = site.Asked.Commands;
        Dictionary<string, JsonElement> scores = (await Read("scores/published")).EnumerateArray().ToDictionary(s => Text(s, "botName"));
        Assert.Equal((15, 0), (scores["seen-often"].GetProperty("trafficScore").GetInt32(), scores["seen-never"].GetProperty("trafficScore").GetInt32()));
        // One query for the visits and three for each fifty pages, however many pages there are.
        Assert.InRange(site.Asked.Commands - before, 1, 1 + 3 * (scores.Count / 50 + 1));

        // What the site adds to the head of a page is not reported as missing.
        JsonElement quality = await Read("quality/seen-often");
        Assert.DoesNotContain("Missing", quality.GetProperty("warnings").GetRawText());
        Assert.Equal(404, (int)(await walker.GetAsync("/api/v2/growth/events/seen-often")).StatusCode);
    }
}
