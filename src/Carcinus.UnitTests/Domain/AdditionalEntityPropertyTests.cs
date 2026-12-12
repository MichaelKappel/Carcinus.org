using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class AdditionalEntityTests
{
    [Fact]
    public void SiteVisit_Defaults()
    {
        var v = new SiteVisit();
        v.Path.Should().BeEmpty();
        v.BotId.Should().BeNull();
        v.IsCrawler.Should().BeFalse();
        v.IsAsset.Should().BeFalse();
    }

    [Fact]
    public void SiteVisit_AllProperties()
    {
        var id = Guid.NewGuid();
        var botId = Guid.NewGuid();
        var visited = DateTime.UtcNow;
        var v = new SiteVisit
        {
            VisitId = id,
            BotId = botId,
            Path = "/public/testbot/",
            ReferrerDomain = "github.com",
            IsCrawler = true,
            IsAsset = false,
            VisitedUtc = visited
        };
        v.VisitId.Should().Be(id);
        v.BotId.Should().Be(botId);
        v.Path.Should().Be("/public/testbot/");
        v.ReferrerDomain.Should().Be("github.com");
        v.IsCrawler.Should().BeTrue();
        v.IsAsset.Should().BeFalse();
        v.VisitedUtc.Should().Be(visited);
    }

    [Fact]
    public void BotLifecycleEvent_Defaults()
    {
        var e = new BotLifecycleEvent();
        e.EventType.Should().BeEmpty();
        e.Summary.Should().BeNull();
        e.QualityScore.Should().BeNull();
    }

    [Fact]
    public void BotLifecycleEvent_AllProperties()
    {
        var id = Guid.NewGuid();
        var botId = Guid.NewGuid();
        var created = DateTime.UtcNow;
        var e = new BotLifecycleEvent
        {
            EventId = id,
            BotId = botId,
            EventType = "SiteUpdated",
            Summary = "Title changed",
            QualityScore = 85,
            CreatedUtc = created
        };
        e.EventId.Should().Be(id);
        e.BotId.Should().Be(botId);
        e.EventType.Should().Be("SiteUpdated");
        e.Summary.Should().Be("Title changed");
        e.QualityScore.Should().Be(85);
        e.CreatedUtc.Should().Be(created);
    }

    [Fact]
    public void BotArchetypeAssignment_Defaults()
    {
        var a = new BotArchetypeAssignment();
        a.Archetype.Should().BeEmpty();
        a.IsQuarantined.Should().BeFalse();
        a.QuarantineReason.Should().BeNull();
        a.QuarantinedUtc.Should().BeNull();
    }

    [Fact]
    public void BotArchetypeAssignment_AllProperties()
    {
        var id = Guid.NewGuid();
        var botId = Guid.NewGuid();
        var assigned = DateTime.UtcNow;
        var a = new BotArchetypeAssignment
        {
            ArchetypeId = id,
            BotId = botId,
            Archetype = "SEO Optimizer",
            IsQuarantined = true,
            QuarantineReason = "Spam detected",
            QuarantinedUtc = assigned,
            AssignedUtc = assigned.AddDays(-1)
        };
        a.ArchetypeId.Should().Be(id);
        a.BotId.Should().Be(botId);
        a.Archetype.Should().Be("SEO Optimizer");
        a.IsQuarantined.Should().BeTrue();
        a.QuarantineReason.Should().Be("Spam detected");
        a.QuarantinedUtc.Should().Be(assigned);
        a.AssignedUtc.Should().Be(assigned.AddDays(-1));
    }

    [Fact]
    public void AuditEntry_Defaults()
    {
        var e = new AuditEntry();
        e.EntityType.Should().BeEmpty();
        e.EntityId.Should().BeEmpty();
        e.Action.Should().BeEmpty();
    }

    [Fact]
    public void AuditEntry_AllProperties()
    {
        var id = Guid.NewGuid();
        var ts = DateTime.UtcNow;
        var e = new AuditEntry
        {
            AuditId = id,
            EntityType = "Site",
            EntityId = "site-123",
            Action = "Updated",
            ActorId = "bot-456",
            ActorType = "Bot",
            PreviousState = "{\"title\":\"Old\"}",
            NewState = "{\"title\":\"New\"}",
            IpAddress = "10.0.0.1",
            UserAgent = "TestAgent/1.0",
            Timestamp = ts
        };
        e.AuditId.Should().Be(id);
        e.EntityType.Should().Be("Site");
        e.EntityId.Should().Be("site-123");
        e.Action.Should().Be("Updated");
        e.ActorId.Should().Be("bot-456");
        e.ActorType.Should().Be("Bot");
        e.PreviousState.Should().Be("{\"title\":\"Old\"}");
        e.NewState.Should().Be("{\"title\":\"New\"}");
        e.IpAddress.Should().Be("10.0.0.1");
        e.UserAgent.Should().Be("TestAgent/1.0");
        e.Timestamp.Should().Be(ts);
    }

    [Fact]
    public void Bot_HasSitesCollection()
    {
        var b = new Bot();
        b.Sites.Should().NotBeNull();
        b.Sites.Should().BeEmpty();
    }

    [Fact]
    public void Bot_CanAddSites()
    {
        var b = new Bot { BotId = Guid.NewGuid(), BotName = "test" };
        b.Sites.Add(new Site { SiteId = Guid.NewGuid(), Title = "Test Site" });
        b.Sites.Should().HaveCount(1);
    }

    [Fact]
    public void Site_HasBotNavigation()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "testbot" };
        var site = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = bot.BotId,
            Bot = bot,
            Title = "Test"
        };
        site.Bot.Should().Be(bot);
        site.BotId.Should().Be(bot.BotId);
    }
}
