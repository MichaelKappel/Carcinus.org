using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Services;

public sealed class GrowthScoreService
{
    private readonly ISiteVisitRepository _visits;
    private readonly QualityScoreService _quality;

    public GrowthScoreService(ISiteVisitRepository visits, QualityScoreService quality)
    {
        _visits = visits;
        _quality = quality;
    }

    public async Task<GrowthScoreResult> CalculateAsync(
        Guid botId, string? html, string? title, string? description, string[]? sameAs, DateTime lastUpdated, CancellationToken ct = default)
    {
        var quality = _quality.Evaluate(html ?? "", title, description, sameAs ?? [], lastUpdated);
        var recentVisits = await _visits.CountByBotIdAsync(botId, DateTime.UtcNow.AddDays(-14), ct);
        var uniqueReferrers = await _visits.CountUniqueReferrersAsync(botId, ct);

        int trafficScore = Math.Min(50, (recentVisits * 5) + (uniqueReferrers * 10));
        int qualityComponent = quality.Score / 2;
        int freshnessBonus = quality.DaysSinceUpdate < 7 ? 5 : 0;
        int sameAsBonus = quality.SameAsCount >= 3 ? 5 : 0;

        int finalScore = Math.Min(100, trafficScore + qualityComponent + freshnessBonus + sameAsBonus);

        return new GrowthScoreResult(finalScore, trafficScore, qualityComponent, freshnessBonus, sameAsBonus);
    }
}

public sealed record GrowthScoreResult(
    int GrowthScore,
    int TrafficScore,
    int QualityComponent,
    int FreshnessBonus,
    int SameAsBonus
);
