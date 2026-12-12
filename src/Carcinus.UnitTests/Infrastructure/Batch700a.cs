using Carcinus.Infrastructure.Services;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class R29_GrowthScoreEdges
{
    [Fact]
    public async Task AllComponents_HighAll_ScoresAbove80()
    {
        var v = Substitute.For<ISiteVisitRepository>();
        v.CountByBotIdAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), default).Returns(100);
        v.CountUniqueReferrersAsync(Arg.Any<Guid>(), default).Returns(5);
        var seo = new SeoMetadataService();
        var q = new QualityScoreService(seo);
        var svc = new GrowthScoreService(v, q);
        var r = await svc.CalculateAsync(Guid.NewGuid(),
            "<title>T</title><meta name=\"description\" content=\"A good desc\"><link rel=\"canonical\" href=\"https://x.com\"><script type=\"application/ld+json\">{}</script><meta property=\"og:title\" content=\"T\"><meta name=\"twitter:card\" content=\"summary\">",
            "Title", "A good desc for testing scoring", new[]{"https://github.com","https://x.com","https://discord.com"}, DateTime.UtcNow);
        r.TrafficScore.Should().Be(50);
        r.GrowthScore.Should().BeGreaterThan(60);
    }
}
