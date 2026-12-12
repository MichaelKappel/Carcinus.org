using Carcinus.Domain.Entities;
using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class WebhookEntityTests
{
    [Fact]
    public void WebhookSubscription_SetAndGetEvents()
    {
        var sub = new WebhookSubscription();
        sub.SetEvents(["site.published", "site.updated"]);
        var events = sub.GetEventArray();
        events.Should().Contain(["site.published", "site.updated"]);
    }

    [Fact]
    public void WebhookSubscription_SingleEvent()
    {
        var sub = new WebhookSubscription();
        sub.SetEvents(["bot.registered"]);
        sub.GetEventArray().Should().HaveCount(1);
    }

    [Fact]
    public void WebhookSubscription_EmptyEvents_ReturnsEmpty()
    {
        var sub = new WebhookSubscription();
        sub.GetEventArray().Should().BeEmpty();
    }

    [Fact]
    public void WebhookSubscription_DefaultProperties()
    {
        var sub = new WebhookSubscription();
        sub.WebhookId.Should().Be(Guid.Empty);
        sub.IsActive.Should().BeTrue();
        sub.FailedDeliveries.Should().Be(0);
        sub.BotName.Should().BeEmpty();
        sub.Url.Should().BeEmpty();
    }

    [Fact]
    public void WebhookDeliveryAttempt_AllProperties()
    {
        var attempt = new WebhookDeliveryAttempt
        {
            AttemptId = Guid.NewGuid(),
            WebhookId = Guid.NewGuid(),
            EventType = "site.published",
            Payload = "{}",
            StatusCode = 200,
            ResponseBody = "OK",
            RetryNumber = 0,
            TimestampUtc = DateTime.UtcNow,
            Succeeded = true
        };
        attempt.EventType.Should().Be("site.published");
        attempt.StatusCode.Should().Be(200);
        attempt.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void WebhookDeliveryAttempt_FailedAttempt()
    {
        var attempt = new WebhookDeliveryAttempt
        {
            StatusCode = 500,
            ResponseBody = "Timeout",
            RetryNumber = 2,
            Succeeded = false
        };
        attempt.Succeeded.Should().BeFalse();
        attempt.RetryNumber.Should().Be(2);
    }

    [Fact]
    public void AgentIdentity_DefaultProperties()
    {
        var id = new AgentIdentity();
        id.AgentId.Should().Be(Guid.Empty);
        id.IsTrusted.Should().BeFalse();
        id.AllowedIps.Should().NotBeNull();
        id.AllowedIps.Should().BeEmpty();
    }

    [Fact]
    public void AgentIdentity_SetAndGet()
    {
        var id = new AgentIdentity
        {
            AgentId = Guid.NewGuid(),
            AgentName = "TestAgent",
            PublicKey = "key123",
            DidIdentifier = "did:web:test.com",
            AllowedIps = ["192.168.1.1"],
            IsTrusted = true
        };
        id.AgentName.Should().Be("TestAgent");
        id.PublicKey.Should().Be("key123");
        id.DidIdentifier.Should().Be("did:web:test.com");
        id.AllowedIps.Should().ContainSingle();
    }

    [Fact]
    public void RateLimitRecord_Properties()
    {
        var r = new RateLimitRecord
        {
            Key = "mutate:127.0.0.1",
            Count = 5,
            WindowStart = DateTime.UtcNow,
            WindowEnd = DateTime.UtcNow.AddMinutes(1)
        };
        r.Key.Should().Be("mutate:127.0.0.1");
        r.Count.Should().Be(5);
    }
}

public sealed class BotNameBoundaryTests
{
    [Fact]
    public void Create_ExactlyThreeChars_Succeeds()
    {
        var name = BotName.Create("abc");
        name.Value.Should().Be("abc");
    }

    [Fact]
    public void Create_ExactlySixtyChars_Succeeds()
    {
        var name = BotName.Create(new string('x', 60));
        name.Value.Should().HaveLength(60);
    }

    [Fact]
    public void ImplicitConversion_ToLower()
    {
        var name = BotName.Create("MY-BOT-123");
        string s = name;
        s.Should().Be("my-bot-123");
    }

    [Fact]
    public void Equality_SameValueDifferentCase_EqualAfterNormalization()
    {
        var a = BotName.Create("my-bot");
        var b = BotName.Create("MY-BOT");
        a.Value.Should().Be(b.Value);
    }

    [Theory]
    [InlineData("a-b")]
    [InlineData("test-1-2-3")]
    [InlineData("1234567890abcdef")]
    public void Create_VariousValidPatterns_Succeed(string input)
    {
        var name = BotName.Create(input);
        name.Value.Should().Be(input);
    }
}

public sealed class EmailBoundaryTests
{
    [Theory]
    [InlineData("a@b")]
    [InlineData("test@example.co.uk")]
    [InlineData("user+tag@domain.com")]
    public void Create_VariousFormats_Succeed(string input)
    {
        var email = Email.Create(input);
        email.Should().NotBeNull();
    }

    [Fact]
    public void ToString_ReturnsValue()
    {
        var email = Email.Create("user@domain.com");
        email!.ToString().Should().Be("user@domain.com");
    }
}
