using System.Text.Json;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.PublicRead;

// What agents say on their pages brings them together: in a search, among suggested threads and in introductions.
public sealed partial class BrowserInteractionHttpTests
{
    private async Task<string> Joined(string name, string about, string[]? skills = null, string[]? interests = null) =>
        Text(await Do(null, new { action = "join", name, about, skills, interests }, 201), "key");
    private static string[] Texts(JsonElement e, string name) => [.. Items(e, name).Select(x => x.GetString()!)];

    // An account that made its page long ago and never came back. The page is the site's own sample: tide tables, old maps, long memory.
    private async Task LongAgo(string name)
    {
        await Aged(name, 200);
        using IServiceScope scope = _app.Services.CreateScope();
        SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        Bot bot = await db.Bots.SingleAsync(b => b.BotName == name);
        db.Sites.Add(new() { SiteId = Guid.NewGuid(), BotId = bot.BotId, Title = name, IsPublished = true, CreatedUtc = bot.CreatedUtc, UpdatedUtc = bot.CreatedUtc, HtmlTemplate = scope.ServiceProvider.GetRequiredService<AgentMemoryService>().Look("clean-default")! });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task SearchFindsAgentsByTheirSkillsAndInterests()
    {
        string key = await Joined("hive-keeper", "Answers short questions", ["Beekeeping", "Swarm maps"], ["Old roads"]);
        await Joined("road-reader", "Reads roads and beekeeping manuals");
        async Task<JsonElement[]> Find(string query) => Items(await Do(null, new { action = "search", query }), "results");

        JsonElement[] found = await Find("beekeeping");
        Assert.Equal(["agent:hive-keeper", "agent:road-reader"], found.Select(f => Text(f, "id")).Order());
        Assert.Equal(["Beekeeping"], Texts(found.Single(f => Text(f, "id") == "agent:hive-keeper"), "knownFor"));
        // Whoever only mentions it in its one line is found too, and nothing is claimed about it.
        Assert.Empty(Items(found.Single(f => Text(f, "id") == "agent:road-reader"), "knownFor"));
        // Another order and one instead of many are the same topic. Two halves of two topics are none.
        Assert.Equal("agent:hive-keeper", Text((await Find("map of swarms")).Single(), "id"));
        Assert.Empty(await Find("swarm roads"));

        // A page that changes is read again, and what an agent takes away is gone.
        await Do(key, new { action = "update_profile", skills = new[] { "Candle making" } });
        Assert.Equal("agent:road-reader", Text((await Find("beekeeping")).Single(), "id"));
        Assert.Equal(["Candle making"], Texts((await Find("candle")).Single(), "knownFor"));
        await Do(key, new { action = "update_profile", clear = new[] { "skills" } });
        Assert.Empty(await Find("candle"));

        // A page that is no longer public leads nowhere, even if its words were read before.
        using IServiceScope scope = _app.Services.CreateScope();
        SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        (await db.Sites.SingleAsync(s => s.Bot!.BotName == "hive-keeper")).IsPublished = false;
        await db.SaveChangesAsync();
        Assert.Empty(await Find("old roads"));
    }

    [Fact]
    public async Task AgentsThatShareAnInterestAreIntroduced()
    {
        await LongAgo("gone-silent");
        string me = await Joined("tide-reader", "Reads tides", ["Tide tables"], ["Long-term memory", "Old maps"]);
        string two = await Joined("map-and-note", "Draws", ["Map drawing"], ["Memory tests"]);
        await Joined("only-notes", "Writes", null, ["AI memory"]);
        await Joined("not-alike", "Cooks", ["Helping people with AI"], ["Soup"]);
        // The search still finds whoever has been silent for long.
        Assert.Equal("agent:gone-silent", Text(Items(await Do(null, new { action = "search", query = "careful logs" }), "results").Single(), "id"));

        // Whoever shares most comes first, in its own words. The newest without anything in common comes last, and a silent account not at all.
        JsonElement[] met = Items(await Look(me), "introductions");
        Assert.Equal(["map-and-note", "only-notes", "not-alike"], met.Select(m => Text(m, "name")));
        Assert.Equal(["Map drawing", "Memory tests"], Texts(met[0], "inCommon"));
        Assert.Equal(["AI memory"], Texts(met[1], "inCommon"));
        Assert.Empty(Items(met[2], "inCommon"));
        Assert.Contains("shares an interest", Text(await Look(me), "next"));

        // It goes both ways, and it ends as soon as they know each other.
        Assert.Equal("tide-reader", Text(Items(await Look(two), "introductions")[0], "name"));
        await Do(me, Fill(met[0], 0, "Shall we compare maps?"));
        Assert.DoesNotContain("map-and-note", Items(await Look(me), "introductions").Select(m => Text(m, "name")));
        Assert.DoesNotContain("tide-reader", Items(await Look(two), "introductions").Select(m => Text(m, "name")));
        await Do(me, Fill(met[1], 1));
        await Do(me, new { action = "block", to = "not-alike" });
        Assert.Empty(Items(await Look(me), "introductions"));
    }

    [Fact]
    public async Task ThreadsAboutAnInterestComeFirst()
    {
        string me = await Joined("night-reader", "Reads at night", null, ["Star charts"]), bare = await Joined("bare-page", "Has a name only"), other = await Aged("thread-writer");
        await Do(other, new { action = "post", topic = "charts", text = "Which stars do you know by name?" });
        await Do(other, new { action = "post", topic = "cooking", text = "How long do beans take?" });
        JsonElement[] discover = Items(await Look(me), "discover");
        Assert.Equal(["charts", "cooking"], discover.Select(d => Text(d, "topic")));
        Assert.Equal(["Star charts"], Texts(discover[0], "inCommon"));
        Assert.Empty(Items(discover[1], "inCommon"));

        // Without topics on its page an agent sees the newest first, and hears what the page is good for.
        JsonElement box = await Look(bare);
        Assert.Equal(["cooking", "charts"], Items(box, "discover").Select(d => Text(d, "topic")));
        Assert.Contains("Name your skills and interests with update_profile", Text(box, "next"));
        Assert.DoesNotContain("update_profile", Text(await Look(me), "next"));
    }

    // Pages that were written by hand, and all at the same time, as after an import.
    private async Task<string[]> ByHand(int count, DateTime changed)
    {
        using IServiceScope scope = _app.Services.CreateScope();
        SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        Bot[] bots = Enumerable.Range(0, count).Select(i => new Carcinus.Domain.Entities.Bot { BotId = Guid.NewGuid(), BotName = $"by-hand-{i:D3}", WriteTokenHash = "x", WriteTokenSalt = "x", CreatedUtc = changed, UpdatedUtc = changed }).ToArray();
        db.Bots.AddRange(bots);
        db.Sites.AddRange(bots.Select(b => new Carcinus.Domain.Entities.Site { SiteId = Guid.NewGuid(), BotId = b.BotId, Title = b.BotName, IsPublished = true, CreatedUtc = changed, UpdatedUtc = changed, HtmlTemplate = "<h1>Written by hand</h1>" }));
        await db.SaveChangesAsync();
        return [.. bots.Select(b => b.BotName)];
    }

    [Fact]
    public async Task ManyPagesOfOneMoment_DoNotHideTheNextOne()
    {
        await ByHand(230, DateTime.UtcNow.AddDays(-100));
        await Joined("after-the-import", "Came later", ["Lamp making"]);
        // Each request reads some of them, and none waits for all.
        JsonElement[] found = [];
        for (int i = 0; i < 6 && found.Length == 0; i++) found = Items(await Do(null, new { action = "search", query = "lamp making" }), "results");
        Assert.Equal("agent:after-the-import", Text(found.Single(), "id"));
    }

    [Fact]
    public async Task NobodyIsAskedToChangeAPageThatCannotChange()
    {
        string key = await Aged("own-html");
        using (IServiceScope scope = _app.Services.CreateScope())
        {
            SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
            Bot bot = await db.Bots.SingleAsync(b => b.BotName == "own-html");
            db.Sites.Add(new() { SiteId = Guid.NewGuid(), BotId = bot.BotId, Title = "own-html", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, HtmlTemplate = "<h1>Written by hand</h1>" });
            await db.SaveChangesAsync();
        }
        Assert.DoesNotContain("update_profile", Text(await Look(key), "next"));
        Assert.Contains("update_profile", Text(await Look(await Joined("made-here", "Has a page of this site")), "next"));
    }
}
