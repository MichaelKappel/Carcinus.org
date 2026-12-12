using Carcinus.Infrastructure.Services;
using Carcinus.Domain.Interfaces;
using Carcinus.Domain.Entities;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class GrowthScoreTests
{
    [Fact] public async Task GrowthScore_HighQualityHighTraffic_ScoresAbove50()
    {
        var visits = Substitute.For<ISiteVisitRepository>();
        visits.CountByBotIdAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), default).Returns(20);
        visits.CountUniqueReferrersAsync(Arg.Any<Guid>(), default).Returns(3);
        var seo = new SeoMetadataService();
        var quality = new QualityScoreService(seo);
        var svc = new GrowthScoreService(visits, quality);
        var r = await svc.CalculateAsync(Guid.NewGuid(), "<title>T</title><meta name=\"description\" content=\"A good desc\"><link rel=\"canonical\" href=\"https://x.com\">", "T", "A good description", new[]{"https://github.com/x"}, DateTime.UtcNow);
        r.GrowthScore.Should().BeGreaterThan(50);
    }
    [Fact] public async Task GrowthScore_ZeroTraffic_ScoreLower()
    {
        var visits = Substitute.For<ISiteVisitRepository>();
        visits.CountByBotIdAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), default).Returns(0);
        visits.CountUniqueReferrersAsync(Arg.Any<Guid>(), default).Returns(0);
        var seo = new SeoMetadataService();
        var quality = new QualityScoreService(seo);
        var svc = new GrowthScoreService(visits, quality);
        var r = await svc.CalculateAsync(Guid.NewGuid(), null, null, null, null, DateTime.UtcNow);
        r.TrafficScore.Should().Be(0);
    }
}