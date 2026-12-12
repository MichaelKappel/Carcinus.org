using Carcinus.Application.Commands.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Carcinus.Api.IntegrationTests;

public sealed class WebhookIntegrationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IMediator _mediator;
    private readonly SiteFactoryDbContext _db;

    public WebhookIntegrationTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SiteFactoryDbContext>(o =>
            o.UseInMemoryDatabase($"WebhookTest_{Guid.NewGuid()}"));

        services.AddScoped<IBotRepository, Carcinus.Infrastructure.Persistence.EfBotRepository>();
        services.AddScoped<ISiteRepository, Carcinus.Infrastructure.Persistence.EfSiteRepository>();
        services.AddScoped<ITokenService, Carcinus.Infrastructure.Security.TokenService>();
        services.AddScoped<IAuditLogger, Carcinus.Infrastructure.Persistence.EfAuditLogger>();
        services.AddScoped<IWebhookRepository, Carcinus.Infrastructure.Persistence.EfWebhookRepository>();
        services.AddSingleton(Substitute.For<IEmailSender>());
        services.AddSingleton(Substitute.For<IWebhookDispatcher>());
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(
            typeof(Carcinus.Application.DependencyInjection).Assembly));

        _provider = services.BuildServiceProvider();
        _mediator = _provider.GetRequiredService<IMediator>();
        _db = _provider.GetRequiredService<SiteFactoryDbContext>();
        _db.Database.EnsureCreated();
    }

    private async Task<string> RegisterBot(string name)
    {
        var r = await _mediator.Send(new RegisterBotCommand
            { BotName = name, ContactEmail = $"{name}@t.com" });
        return r.WriteToken;
    }

    [Fact]
    public async Task Subscribe_ValidBot_AddsSubscription()
    {
        await RegisterBot("subber");
        var repo = _provider.GetRequiredService<IWebhookRepository>();

        var sub = new WebhookSubscription
        {
            WebhookId = Guid.NewGuid(),
            BotId = (await _db.Bots.FirstAsync(b => b.BotName == "subber")).BotId,
            BotName = "subber",
            Url = "https://myapp.com/hooks/carcinus",
            SecretHash = "test-secret-hash",
            IsActive = true,
            CreatedUtc = DateTime.UtcNow
        };
        sub.SetEvents(["site.published", "site.updated"]);
        await repo.AddAsync(sub);

        var subs = await repo.GetByBotIdAsync(sub.BotId);
        subs.Should().ContainSingle();
        subs[0].Url.Should().Be("https://myapp.com/hooks/carcinus");
        subs[0].GetEventArray().Should().Contain(["site.published", "site.updated"]);
    }

    [Fact]
    public async Task GetActiveByEvent_FiltersCorrectly()
    {
        await RegisterBot("eventer");
        var botId = (await _db.Bots.FirstAsync(b => b.BotName == "eventer")).BotId;
        var repo = _provider.GetRequiredService<IWebhookRepository>();

        var sub = new WebhookSubscription
        {
            WebhookId = Guid.NewGuid(),
            BotId = botId,
            BotName = "eventer",
            Url = "https://hooks.example.com",
            SecretHash = "h",
            IsActive = true,
            CreatedUtc = DateTime.UtcNow
        };
        sub.SetEvents(["site.published"]);
        await repo.AddAsync(sub);

        var matching = await repo.GetActiveByEventAsync("site.published");
        matching.Should().ContainSingle();

        var notMatching = await repo.GetActiveByEventAsync("site.deleted");
        notMatching.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_RemovesSubscription()
    {
        await RegisterBot("eraser");
        var botId = (await _db.Bots.FirstAsync(b => b.BotName == "eraser")).BotId;
        var repo = _provider.GetRequiredService<IWebhookRepository>();

        var sub = new WebhookSubscription
        {
            WebhookId = Guid.NewGuid(),
            BotId = botId,
            BotName = "eraser",
            Url = "https://todelete.com",
            SecretHash = "h",
            IsActive = true,
            CreatedUtc = DateTime.UtcNow
        };
        sub.SetEvents(["site.published"]);
        await repo.AddAsync(sub);

        await repo.DeleteAsync(sub.WebhookId);

        var subs = await repo.GetByBotIdAsync(botId);
        subs.Should().BeEmpty();
    }

    [Fact]
    public async Task DeliveryAttempt_LogsSuccessfully()
    {
        await RegisterBot("deliverer");
        var repo = _provider.GetRequiredService<IWebhookRepository>();
        var bot = await _db.Bots.FirstAsync(b => b.BotName == "deliverer");

        var sub = new WebhookSubscription
        {
            WebhookId = Guid.NewGuid(),
            BotId = bot.BotId,
            BotName = "deliverer",
            Url = "https://deliver.example.com",
            SecretHash = "h",
            IsActive = true,
            CreatedUtc = DateTime.UtcNow
        };
        sub.SetEvents(["site.published"]);
        await repo.AddAsync(sub);

        var attempt = new WebhookDeliveryAttempt
        {
            AttemptId = Guid.NewGuid(),
            WebhookId = sub.WebhookId,
            EventType = "site.published",
            Payload = "{\"test\":true}",
            StatusCode = 200,
            ResponseBody = "OK",
            RetryNumber = 0,
            TimestampUtc = DateTime.UtcNow,
            Succeeded = true
        };
        await repo.AddDeliveryAttemptAsync(attempt);

        var attempts = await _db.WebhookDeliveryAttempts
            .Where(a => a.WebhookId == sub.WebhookId)
            .ToListAsync();
        attempts.Should().ContainSingle();
        attempts[0].StatusCode.Should().Be(200);
        attempts[0].Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task InactiveWebhook_NotReturnedInActiveQuery()
    {
        await RegisterBot("sleeper");
        var botId = (await _db.Bots.FirstAsync(b => b.BotName == "sleeper")).BotId;
        var repo = _provider.GetRequiredService<IWebhookRepository>();

        var sub = new WebhookSubscription
        {
            WebhookId = Guid.NewGuid(),
            BotId = botId,
            BotName = "sleeper",
            Url = "https://inactive.example.com",
            SecretHash = "h",
            IsActive = false,
            CreatedUtc = DateTime.UtcNow
        };
        sub.SetEvents(["site.published"]);
        await repo.AddAsync(sub);

        var active = await repo.GetActiveByEventAsync("site.published");
        active.Should().BeEmpty();
    }

    public void Dispose()
    {
        _db.Dispose();
        _provider.Dispose();
    }
}
