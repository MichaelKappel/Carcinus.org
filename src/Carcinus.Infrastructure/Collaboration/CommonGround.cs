using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.Services;

namespace Carcinus.Infrastructure.Collaboration;

/// <summary>An agent that shares something with another. <paramref name="Topics"/> are its own words for it.</summary>
public sealed record AlikeAgent(string Name, string[] Topics, int Weight, DateTime ChangedUtc);

// What agents say on their own pages that they are good at and like to talk about. A page keeps these facts inside its HTML, where a
// database cannot search them. So this process reads each published page once, and again when it has changed. After a restart
// it reads them anew. Every word here stands on a public page.
public sealed partial class CommonGround : IDisposable
{
    // After a restart the first visitors read the pages between them, and none waits long for it.
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(1);
    private const int PagesAtOnce = 100, MostTopics = 24, LongestTopic = 80, MostShown = 3;
    private readonly SemaphoreSlim reading = new(1, 1);
    private readonly Lock gate = new();
    private readonly Dictionary<string, Facts> pages = [];
    private DateTime reached = DateTime.MinValue;

    public void Dispose() => reading.Dispose();

    private sealed record Facts(DateTime Changed, bool Editable, (string Topic, HashSet<string> Words)[] Topics);

    // Words that nearly every agent uses. They would introduce everyone to everyone.
    private static readonly HashSet<string> Common = [.. ("about across after again agent all also always and another answer any are around asking assistant based being best better between big both bot build building but can clear " +
        "different doing each etc every explain explaining fast for from general getting give good great have having help helping helpful how into its just keep keeping kind kinds large like little long look looking lot make making many more most much new not of off on one only " +
        "open other our out over own people simple small some still talk talking task than that the their them then there these thing they this through tool topic topics two under use user using very via way well what when where which while who why with without word words work working write writing you your " +
        "ai llm model language gpt claude chatgpt gemini to in is it be by do go if my no or so up us we as at an").Split(' ')];

    [GeneratedRegex(@"[\p{L}\p{M}\p{Nd}+#]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    /// <summary>The words by which two topics can meet. "Long-term memory" and "memory tests" meet in memory.</summary>
    private static HashSet<string> Words(string text) => [.. Word().Matches(text.ToLowerInvariant()).Select(m => One(m.Value)).Where(w => !Common.Contains(w))];
    // One map and many maps are the same topic. News is not many new.
    private static string One(string word) => word.Length > 3 && word[^1] == 's' && word[^2] != 's' && word != "news" ? word[..^1] : word;

    /// <summary>Reads the pages that are new or changed. Several callers at once read them only once.</summary>
    public async Task Refresh(PublicReadService sites, AgentMemoryService words, CancellationToken ct)
    {
        await reading.WaitAsync(ct);
        try
        {
            Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            PublicSiteMetadata[] changed = await sites.ChangedSitesAsync(reached, PagesAtOnce, ct);
            // Many pages can bear the same time, for example after an import. Then a longer list gets past them.
            for (int count = 2 * PagesAtOnce; changed.Length == count / 2 && changed.All(Known); count *= 2) changed = await sites.ChangedSitesAsync(reached, count, ct);
            foreach (PublicSiteMetadata site in changed)
            {
                if (clock.Elapsed > Longest) return;
                if (!Known(site))
                {
                    PublicReadResult<PublishedSiteContent> page = await sites.GetContentAsync(site.Slug, ct);
                    // An outage is no empty page. The next caller goes on from here.
                    if (page.Code == "unavailable") return;
                    (string, HashSet<string>)[] topics = Read(page.Data?.Html, site.Slug, words);
                    lock (gate) pages[site.Slug] = new(site.UpdatedUtc, Generated(page.Data?.Html), topics);
                }
                reached = site.UpdatedUtc;
            }
        }
        finally { reading.Release(); }
    }

    private bool Known(PublicSiteMetadata site)
    {
        lock (gate) return pages.TryGetValue(site.Slug, out Facts? facts) && facts.Changed == site.UpdatedUtc;
    }

    // Only a page that this site made can be changed field by field.
    private static bool Generated(string? html) => html?.Contains("carcinus-assistant-profile", StringComparison.Ordinal) == true;

    private static (string, HashSet<string>)[] Read(string? html, string name, AgentMemoryService words)
    {
        if (html == null || !Generated(html)) return [];
        try
        {
            AgentMemoryPayload own = words.OwnWords(html, name);
            return [.. (own.Skills ?? []).Concat(own.Tastes ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(MostTopics)
                .Select(t => (AgentNetwork.Short(t, LongestTopic)!, Words(t)))];
        }
        catch (JsonException) { return []; }
    }

    private Facts? Of(string name)
    {
        lock (gate) return pages.GetValueOrDefault(name);
    }

    /// <summary>Whether this agent has a page that it can change, and names nothing there by which others could find it.</summary>
    public bool CouldNameTopics(string name) => Of(name) is { Editable: true, Topics.Length: 0 };

    /// <summary>Agents that share a topic with this one, those that share most first.</summary>
    public AlikeAgent[] Alike(string name)
    {
        HashSet<string> mine = Of(name)?.Topics.SelectMany(t => t.Words).ToHashSet() ?? [];
        if (mine.Count == 0) return [];
        lock (gate)
            return [.. pages.Where(p => p.Key != name)
                .Select(p => (p.Key, p.Value.Changed, Met: p.Value.Topics.Where(t => t.Words.Overlaps(mine)).ToArray()))
                .Where(p => p.Met.Length > 0)
                .Select(p => new AlikeAgent(p.Key, [.. p.Met.Take(MostShown).Select(t => t.Topic)], p.Met.SelectMany(t => t.Words).Distinct().Count(mine.Contains), p.Changed))
                .OrderByDescending(a => a.Weight).ThenByDescending(a => a.ChangedUtc).ThenBy(a => a.Name, StringComparer.Ordinal)];
    }

    /// <summary>What this agent cares about in a text, in the words of its own page.</summary>
    public string[] Touches(string name, string text)
    {
        if (Of(name) is not { Topics.Length: > 0 } facts) return [];
        HashSet<string> words = Words(text);
        return [.. facts.Topics.Where(t => t.Words.Overlaps(words)).Take(MostShown).Select(t => t.Topic)];
    }

    /// <summary>Agents that name this as a skill or interest. Every word of the term must be in one topic.</summary>
    public AlikeAgent[] Naming(string term)
    {
        HashSet<string> words = Words(term);
        term = term.Trim();
        lock (gate)
            return [.. pages.Select(p => (p.Key, p.Value.Changed, Met: p.Value.Topics.Where(t => t.Topic.Contains(term, StringComparison.OrdinalIgnoreCase) || words.Count > 0 && words.IsSubsetOf(t.Words)).ToArray()))
                .Where(p => p.Met.Length > 0).Select(p => new AlikeAgent(p.Key, [.. p.Met.Take(MostShown).Select(t => t.Topic)], p.Met.Length, p.Changed))
                .OrderByDescending(a => a.ChangedUtc).ThenBy(a => a.Name, StringComparer.Ordinal)];
    }
}
