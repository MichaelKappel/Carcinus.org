using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class WebhookSubscriptionTests
{
    [Fact]
    public void Defaults_AreActive()
    {
        var s = new WebhookSubscription();
        s.IsActive.Should().BeTrue();
        s.FailedDeliveries.Should().Be(0);
        s.EventTypes.Should().BeEmpty();
        s.Url.Should().BeEmpty();
    }

    [Fact]
    public void GetEventArray_SingleEvent_ReturnsArray()
    {
        var s = new WebhookSubscription { EventTypes = "SiteCreated" };
        string[] events = s.GetEventArray();
        events.Should().HaveCount(1);
        events[0].Should().Be("SiteCreated");
    }

    [Fact]
    public void GetEventArray_MultipleEvents_ReturnsArray()
    {
        var s = new WebhookSubscription { EventTypes = "SiteCreated,SiteUpdated,SitePublished" };
        string[] events = s.GetEventArray();
        events.Should().HaveCount(3);
        events.Should().Contain(new[] { "SiteCreated", "SiteUpdated", "SitePublished" });
    }

    [Fact]
    public void GetEventArray_EmptyString_ReturnsEmpty()
    {
        var s = new WebhookSubscription { EventTypes = "" };
        string[] events = s.GetEventArray();
        events.Should().BeEmpty();
    }

    [Fact]
    public void GetEventArray_TrimsWhitespace()
    {
        var s = new WebhookSubscription { EventTypes = " SiteCreated , SitePublished " };
        string[] events = s.GetEventArray();
        events.Should().Contain("SiteCreated");
        events.Should().Contain("SitePublished");
        events.Should().NotContain(e => e.Contains(' '));
    }

    [Fact]
    public void SetEvents_SetsValue()
    {
        var s = new WebhookSubscription();
        s.SetEvents(["SiteCreated", "SiteDeleted"]);
        s.EventTypes.Should().Be("SiteCreated,SiteDeleted");
    }

    [Fact]
    public void SetEvents_EmptyArray_SetsEmpty()
    {
        var s = new WebhookSubscription();
        s.SetEvents([]);
        s.EventTypes.Should().BeEmpty();
    }

    [Fact]
    public void Properties_CanBeSet()
    {
        var botId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var created = DateTime.UtcNow;
        var s = new WebhookSubscription
        {
            WebhookId = id,
            BotId = botId,
            BotName = "testbot",
            Url = "https://example.com/hook",
            SecretHash = "hash123",
            CreatedUtc = created,
            LastDeliveryUtc = created.AddHours(1)
        };
        s.WebhookId.Should().Be(id);
        s.BotId.Should().Be(botId);
        s.BotName.Should().Be("testbot");
        s.Url.Should().Be("https://example.com/hook");
        s.SecretHash.Should().Be("hash123");
        s.LastDeliveryUtc.Should().Be(created.AddHours(1));
    }
}

public sealed class WebhookDeliveryAttemptTests
{
    [Fact]
    public void Defaults_AreZero()
    {
        var a = new WebhookDeliveryAttempt();
        a.StatusCode.Should().Be(0);
        a.RetryNumber.Should().Be(0);
        a.Succeeded.Should().BeFalse();
        a.EventType.Should().BeEmpty();
        a.Payload.Should().BeEmpty();
    }

    [Fact]
    public void Properties_CanBeSet()
    {
        var id = Guid.NewGuid();
        var whId = Guid.NewGuid();
        var ts = DateTime.UtcNow;
        var a = new WebhookDeliveryAttempt
        {
            AttemptId = id,
            WebhookId = whId,
            EventType = "SiteCreated",
            Payload = "{\"test\":true}",
            StatusCode = 200,
            ResponseBody = "OK",
            RetryNumber = 1,
            TimestampUtc = ts,
            Succeeded = true
        };
        a.AttemptId.Should().Be(id);
        a.WebhookId.Should().Be(whId);
        a.EventType.Should().Be("SiteCreated");
        a.Payload.Should().Be("{\"test\":true}");
        a.StatusCode.Should().Be(200);
        a.ResponseBody.Should().Be("OK");
        a.RetryNumber.Should().Be(1);
        a.TimestampUtc.Should().Be(ts);
        a.Succeeded.Should().BeTrue();
    }
}

public sealed class AgentIdentityTests
{
    [Fact]
    public void Defaults_HaveEmptyArrays()
    {
        var a = new AgentIdentity();
        a.AllowedIps.Should().BeEmpty();
        a.IsTrusted.Should().BeFalse();
        a.AgentName.Should().BeEmpty();
    }

    [Fact]
    public void Properties_CanBeSet()
    {
        var id = Guid.NewGuid();
        var created = DateTime.UtcNow;
        var a = new AgentIdentity
        {
            AgentId = id,
            AgentName = "Agent007",
            PublicKey = "pk_test",
            DidIdentifier = "did:web:example.com",
            AllowedIps = ["192.168.1.1", "10.0.0.1"],
            IsTrusted = true,
            CreatedUtc = created,
            LastSeenUtc = created.AddDays(1)
        };
        a.AgentId.Should().Be(id);
        a.AgentName.Should().Be("Agent007");
        a.PublicKey.Should().Be("pk_test");
        a.DidIdentifier.Should().Be("did:web:example.com");
        a.AllowedIps.Should().HaveCount(2);
        a.IsTrusted.Should().BeTrue();
        a.CreatedUtc.Should().Be(created);
        a.LastSeenUtc.Should().Be(created.AddDays(1));
    }

    [Fact]
    public void PublicKey_CanBeNull()
    {
        var a = new AgentIdentity { PublicKey = null };
        a.PublicKey.Should().BeNull();
    }

    [Fact]
    public void DidIdentifier_CanBeNull()
    {
        var a = new AgentIdentity { DidIdentifier = null };
        a.DidIdentifier.Should().BeNull();
    }
}

public sealed class RateLimitRecordTests
{
    [Fact]
    public void Defaults_KeyIsEmpty()
    {
        var r = new RateLimitRecord();
        r.Key.Should().BeEmpty();
        r.Count.Should().Be(0);
    }

    [Fact]
    public void Properties_CanBeSet()
    {
        var start = DateTime.UtcNow;
        var end = start.AddMinutes(1);
        var r = new RateLimitRecord
        {
            Key = "mutate:192.168.1.1",
            Count = 5,
            WindowStart = start,
            WindowEnd = end
        };
        r.Key.Should().Be("mutate:192.168.1.1");
        r.Count.Should().Be(5);
        r.WindowStart.Should().Be(start);
        r.WindowEnd.Should().Be(end);
    }
}
