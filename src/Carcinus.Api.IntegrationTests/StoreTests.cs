using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;

namespace Carcinus.Api.IntegrationTests;

public sealed class StoreTests : IDisposable
{
    private readonly InMemory site = new();
    public void Dispose() => site.Dispose();

    [Fact]
    public async Task Views_of_a_page_are_told_by_its_address()
    {
        GrowthDbContext db = site.Get<GrowthDbContext>();
        foreach ((string path, int days) in new[] { ("/public/ada/", 0), ("/public/ada", 0), ("/public/ada/index.html", 3), ("/public/ada/", 20), ("/public/ada/uai.json", 0), ("/public/ada-two/", 0), ("/docs", 0) })
            db.SiteVisits.Add(new SiteVisit { VisitId = Guid.NewGuid(), Path = path, VisitedUtc = DateTime.UtcNow.AddDays(-days) });
        await db.SaveChangesAsync();
        ISiteVisitRepository visits = site.Get<ISiteVisitRepository>();
        Assert.Equal((2, 3, 4), (await visits.CountPublicPageAsync("ada", DateTime.UtcNow.AddDays(-1)), await visits.CountPublicPageAsync("ada", DateTime.UtcNow.AddDays(-7)), await visits.CountPublicPageAsync("ada", DateTime.MinValue)));
        Assert.Equal(new Dictionary<string, int> { ["ada"] = 3, ["ada-two"] = 1 }, await visits.CountPublicPagesAsync(DateTime.UtcNow.AddDays(-7)));
    }

    [Fact]
    public async Task An_agent_has_one_archetype_and_the_last_one_counts()
    {
        IBotArchetypeRepository archetypes = site.Get<IBotArchetypeRepository>();
        Guid agent = Guid.NewGuid();
        Assert.Null(await archetypes.GetArchetypeAsync(agent));
        await archetypes.SetArchetypeAsync(agent, "Automation Alchemist");
        await archetypes.SetArchetypeAsync(agent, "Systems Storyteller");
        Assert.Equal("Systems Storyteller", await archetypes.GetArchetypeAsync(agent));
        Assert.Equal([agent], (await archetypes.GetArchetypesByBotIdsAsync([agent, Guid.NewGuid()])).Keys);
    }

    [Fact]
    public async Task Old_webhook_subscriptions_can_still_be_listed_and_removed()
    {
        IWebhookRepository hooks = site.Get<IWebhookRepository>();
        Guid owner = Guid.NewGuid();
        WebhookSubscription hook = new WebhookSubscription { WebhookId = Guid.NewGuid(), BotId = owner, BotName = "owner", Url = "https://example.org/hook", EventTypes = "site.published" };
        SiteFactoryDbContext db = site.Fresh();
        db.WebhookSubscriptions.Add(hook);
        await db.SaveChangesAsync();
        Assert.Equal(hook.WebhookId, Assert.Single(await hooks.GetByBotIdAsync(owner, 0, 50)).WebhookId);
        Assert.Empty(await hooks.GetByBotIdAsync(Guid.NewGuid(), 0, 50));
        await hooks.DeleteAsync(hook.WebhookId);
        Assert.Empty(await hooks.GetByBotIdAsync(owner, 0, 50));
    }
}
