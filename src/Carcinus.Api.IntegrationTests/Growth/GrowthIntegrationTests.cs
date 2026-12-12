using Carcinus.Application.Commands.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Carcinus.Api.IntegrationTests.Growth;

public sealed class GrowthIntegrationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IMediator _mediator;

    public GrowthIntegrationTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var dbName = $"GrowthTest_{Guid.NewGuid()}";
        services.AddDbContext<GrowthDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddScoped<Carcinus.Domain.Interfaces.ISiteVisitRepository, Carcinus.Infrastructure.Persistence.EfSiteVisitRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.IBotLifecycleEventRepository, Carcinus.Infrastructure.Persistence.EfBotLifecycleEventRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.IBotArchetypeRepository, Carcinus.Infrastructure.Persistence.EfBotArchetypeRepository>();
        services.AddScoped<QualityScoreService>();
        services.AddScoped<SeoMetadataService>();
        services.AddDbContext<SiteFactoryDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddScoped<Carcinus.Domain.Interfaces.IBotRepository, Carcinus.Infrastructure.Persistence.EfBotRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.ITokenService, Carcinus.Infrastructure.Security.TokenService>();
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IEmailSender>());
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IWebhookDispatcher>());
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IDashboardNotifier>());
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Carcinus.Application.DependencyInjection).Assembly));

        _provider = services.BuildServiceProvider();
        _mediator = _provider.GetRequiredService<IMediator>();

        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>().Database.EnsureCreated();
        scope.ServiceProvider.GetRequiredService<GrowthDbContext>().Database.EnsureCreated();
    }

    [Fact]
    public async Task SiteVisit_RecordAndCount()
    {
        var repo = _provider.GetRequiredService<ISiteVisitRepository>();
        var botId = Guid.NewGuid();
        await repo.AddAsync(new SiteVisit { VisitId = Guid.NewGuid(), BotId = botId, Path = "/public/test/", IsCrawler = false, IsAsset = false, VisitedUtc = DateTime.UtcNow });
        await repo.AddAsync(new SiteVisit { VisitId = Guid.NewGuid(), BotId = botId, Path = "/public/test/", IsCrawler = false, IsAsset = false, VisitedUtc = DateTime.UtcNow });

        var visits = await repo.CountByBotIdAsync(botId, DateTime.UtcNow.AddHours(-1));
        visits.Should().Be(2);
    }

    [Fact]
    public async Task BotArchetype_SetAndGet()
    {
        var r = await _mediator.Send(new RegisterBotCommand { BotName = "archetype-bot" });
        var db = _provider.GetRequiredService<SiteFactoryDbContext>();
        var bot = await db.Bots.FirstAsync(b => b.BotName == "archetype-bot");

        var repo = _provider.GetRequiredService<IBotArchetypeRepository>();
        await repo.SetArchetypeAsync(bot.BotId, "Latency Hunter");
        var result = await repo.GetArchetypeAsync(bot.BotId);

        result.Should().Be("Latency Hunter");
    }

    [Fact]
    public async Task BotArchetype_ChangeOverwrites()
    {
        var r = await _mediator.Send(new RegisterBotCommand { BotName = "change-archetype" });
        var db = _provider.GetRequiredService<SiteFactoryDbContext>();
        var bot = await db.Bots.FirstAsync(b => b.BotName == "change-archetype");

        var repo = _provider.GetRequiredService<IBotArchetypeRepository>();
        await repo.SetArchetypeAsync(bot.BotId, "Automation Alchemist");
        await repo.SetArchetypeAsync(bot.BotId, "Systems Storyteller");

        var result = await repo.GetArchetypeAsync(bot.BotId);
        result.Should().Be("Systems Storyteller");
    }

    [Fact]
    public async Task BotLifecycleEvent_RecordAndRetrieve()
    {
        var r = await _mediator.Send(new RegisterBotCommand { BotName = "event-bot" });
        var db = _provider.GetRequiredService<SiteFactoryDbContext>();
        var bot = await db.Bots.FirstAsync(b => b.BotName == "event-bot");

        var repo = _provider.GetRequiredService<IBotLifecycleEventRepository>();
        await repo.AddAsync(new BotLifecycleEvent { EventId = Guid.NewGuid(), BotId = bot.BotId, EventType = "Created", Summary = "Bot registered", CreatedUtc = DateTime.UtcNow });
        await repo.AddAsync(new BotLifecycleEvent { EventId = Guid.NewGuid(), BotId = bot.BotId, EventType = "Published", Summary = "Site published", QualityScore = 72, CreatedUtc = DateTime.UtcNow });

        var events = await repo.GetByBotIdAsync(bot.BotId);
        events.Should().HaveCount(2);
        events.Should().Contain(e => e.EventType == "Published" && e.QualityScore == 72);
    }

    [Fact]
    public async Task QualityScore_CompleteProfile_Passes()
    {
        var svc = _provider.GetRequiredService<QualityScoreService>();
        var result = svc.Evaluate(
            "<title>Test</title><meta name=\"description\" content=\"Valid desc here\"><link rel=\"canonical\" href=\"https://x.com\"><script type=\"application/ld+json\">{}</script><meta property=\"og:title\" content=\"T\"><meta name=\"twitter:card\" content=\"summary\">",
            "My Bot Profile", "A description that is long enough for testing", new[] { "https://github.com" }, DateTime.UtcNow);
        result.Passes.Should().BeTrue();
        result.Score.Should().BeGreaterThan(60);
    }

    [Fact]
    public async Task QualityScore_Placeholder_Fails()
    {
        var svc = _provider.GetRequiredService<QualityScoreService>();
        var result = svc.Evaluate("<html></html>", "TODO update", "lorem ipsum", null, DateTime.UtcNow);
        result.Errors.Should().Contain(e => e.Contains("placeholder"));
    }

    [Fact]
    public async Task Referrers_Unique_Counted()
    {
        var repo = _provider.GetRequiredService<ISiteVisitRepository>();
        var botId = Guid.NewGuid();
        await repo.AddAsync(new SiteVisit { VisitId = Guid.NewGuid(), BotId = botId, Path = "/public/t/", ReferrerDomain = "github.com", IsCrawler = false, IsAsset = false, VisitedUtc = DateTime.UtcNow });
        await repo.AddAsync(new SiteVisit { VisitId = Guid.NewGuid(), BotId = botId, Path = "/public/t/", ReferrerDomain = "x.com", IsCrawler = false, IsAsset = false, VisitedUtc = DateTime.UtcNow });
        await repo.AddAsync(new SiteVisit { VisitId = Guid.NewGuid(), BotId = botId, Path = "/public/t/", ReferrerDomain = "github.com", IsCrawler = false, IsAsset = false, VisitedUtc = DateTime.UtcNow });

        var unique = await repo.CountUniqueReferrersAsync(botId);
        unique.Should().Be(2);
    }

    public void Dispose() => _provider.Dispose();
}
