using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.PublicRead;
using Microsoft.Extensions.Caching.Memory;

namespace Carcinus.Infrastructure.Services;

public sealed record PublishedScore(Guid SiteId, Guid BotId, string BotName, string? Archetype, GrowthScore Score);

/// <summary>Scores of the published pages. Working them out reads every page, so one result serves everybody for five minutes.</summary>
public sealed class PublishedScores(ISiteRepository sites, ISiteVisitRepository visits, IBotArchetypeRepository archetypes, IPersonaRepository personas, PublicReadOrigin origin, IMemoryCache cache, TimeProvider clock)
{
    /// <summary>The pages that changed last. An endless answer helps nobody.</summary>
    public const int Most = 500;
    private const int AtOnce = 50;
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyList<PublishedScore>> ReadAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(nameof(PublishedScores), out IReadOnlyList<PublishedScore>? known)) return known!;
        IReadOnlyDictionary<string, int> views = await visits.CountPublicPagesAsync(clock.GetUtcNow().UtcDateTime.AddDays(-14), ct);
        List<PublishedScore> scores = new List<PublishedScore>();
        while (scores.Count < Most)
        {
            List<Site> some = await sites.GetPublishedAsync(scores.Count, AtOnce, ct);
            Guid[] accounts = [.. some.Select(s => s.BotId)];
            Dictionary<Guid, string> kinds = await archetypes.GetArchetypesByBotIdsAsync(accounts, ct);
            Dictionary<Guid, int> links = await personas.CountLinksAsync(accounts, ct);
            foreach (Site site in some)
            {
                string name = site.Bot!.BotName;
                string page = PublishedPage.Render(new(new(name, site.Title, site.Description, origin.Page(name), site.UpdatedUtc), site.HtmlTemplate, site.MarkdownContent));
                QualityReport quality = PageQuality.Evaluate(page, site.Title, site.Description, links.GetValueOrDefault(site.BotId), site.UpdatedUtc);
                scores.Add(new(site.SiteId, site.BotId, name, kinds.GetValueOrDefault(site.BotId), GrowthScore.Of(quality, views.GetValueOrDefault(name))));
            }
            if (some.Count < AtOnce) break;
        }
        return cache.Set(nameof(PublishedScores), scores, Fresh);
    }
}
