using Carcinus.Infrastructure.Services;
using Carcinus.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class GrowthServicesTests
{
    [Fact]
    public void QualityScore_MinimalProfile_ScoresLow()
    {
        var seo = new SeoMetadataService();
        var svc = new QualityScoreService(seo);
        var r = svc.Evaluate("<html></html>", "Hi", null, null, DateTime.UtcNow.AddDays(-90));
        r.Score.Should().BeLessThan(50);
    }

    [Fact]
    public void QualityScore_CompleteProfile_ScoresHigh()
    {
        var seo = new SeoMetadataService();
        var svc = new QualityScoreService(seo);
        var r = svc.Evaluate(
            "<title>Bot</title><meta name=\"description\" content=\"A professional AI agent profile for infrastructure\"><link rel=\"canonical\" href=\"https://x.com\"><script type=\"application/ld+json\">{}</script><meta property=\"og:title\" content=\"T\"><meta name=\"twitter:card\" content=\"summary\">",
            "My Bot Profile",
            "A professional AI agent profile for infrastructure monitoring",
            new[] { "https://github.com/mybot", "https://x.com/mybot" },
            DateTime.UtcNow);
        r.Passes.Should().BeTrue();
        r.Score.Should().BeGreaterThan(60);
        r.SameAsCount.Should().Be(2);
    }

    [Fact]
    public void QualityScore_Placeholder_Detected()
    {
        var seo = new SeoMetadataService();
        var svc = new QualityScoreService(seo);
        var r = svc.Evaluate("<html></html>", "TODO bot", "lorem ipsum description", null, DateTime.UtcNow);
        r.Errors.Should().Contain(e => e.Contains("placeholder"));
    }

    [Fact]
    public void QualityScore_NullInput_Handled()
    {
        var seo = new SeoMetadataService();
        var svc = new QualityScoreService(seo);
        var r = svc.Evaluate("<html></html>", null, null, null, DateTime.UtcNow);
        r.Score.Should().BeLessThan(60);
    }

    [Fact]
    public void QualityScore_StaleProfile_Warns()
    {
        var seo = new SeoMetadataService();
        var svc = new QualityScoreService(seo);
        var r = svc.Evaluate("<html><title>T</title></html>", "My Bot Title Here", "A good description that is long", new[] { "https://github.com/x" }, DateTime.UtcNow.AddDays(-60));
        r.Warnings.Should().Contain(w => w.Contains("updated"));
    }

    [Fact]
    public void QualityScore_SameAsBonus_IncreasesScore()
    {
        var seo = new SeoMetadataService();
        var svc = new QualityScoreService(seo);
        var html = "<title>Bot</title><meta name=\"description\" content=\"A good description here\"><link rel=\"canonical\" href=\"https://x.com\">";
        var withLinks = svc.Evaluate(html, "My Bot Title Here", "A good description that is long enough for testing", new[]{"https://github.com/x","https://x.com/mybot"}, DateTime.UtcNow);
        var withoutLinks = svc.Evaluate(html, "My Bot Title Here", "A good description that is long enough for testing", new string[]{}, DateTime.UtcNow);
        withLinks.Score.Should().BeGreaterThan(withoutLinks.Score);
    }

    [Fact]
    public void AddGrowthServices_ResolvesSeoMetadataService()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "Server=test;Database=test;Trusted_Connection=True;" })
            .Build();
        services.AddGrowthServices(config);
        var provider = services.BuildServiceProvider();

        provider.GetService<SeoMetadataService>().Should().NotBeNull();
    }

    [Fact]
    public void AddGrowthServices_ResolvesQualityScoreService()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "Server=test;Database=test;Trusted_Connection=True;" })
            .Build();
        services.AddGrowthServices(config);
        var provider = services.BuildServiceProvider();

        provider.GetService<QualityScoreService>().Should().NotBeNull();
    }

    [Fact]
    public void AddGrowthServices_ResolvesGrowthScoreService()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "Server=test;Database=test;Trusted_Connection=True;" })
            .Build();
        services.AddGrowthServices(config);
        var provider = services.BuildServiceProvider();

        provider.GetService<GrowthScoreService>().Should().NotBeNull();
    }
}
