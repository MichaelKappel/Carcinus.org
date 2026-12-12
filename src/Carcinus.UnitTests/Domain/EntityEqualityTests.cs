using FluentAssertions;
using Carcinus.Domain.Entities;
using Carcinus.Domain.ValueObjects;

namespace Carcinus.UnitTests.Domain;

public sealed class EntityEqualityTests
{
    [Fact] public void Site_Defaults() { var s = new Site(); s.IsPublished.Should().BeFalse(); s.Version.Should().Be(1); }
    [Fact] public void Bot_SitesDefaultsEmpty() { new Bot().Sites.Should().BeEmpty(); }
    [Fact] public void Audit_PreviousNewStateNull() { var a = new AuditEntry(); a.PreviousState.Should().BeNull(); a.NewState.Should().BeNull(); }
    [Fact] public void WebhookSub_DefaultsActive() { new WebhookSubscription().IsActive.Should().BeTrue(); }
    [Fact] public void WebhookDeliv_SucceededProp() { new WebhookDeliveryAttempt { Succeeded = true }.Succeeded.Should().BeTrue(); }
    [Fact] public void AgentId_AllowedIpsEmpty() { new AgentIdentity().AllowedIps.Should().BeEmpty(); }
    [Fact] public void RateLimit_WindowOrder() { var r = new RateLimitRecord { WindowStart = DateTime.UtcNow, WindowEnd = DateTime.UtcNow.AddMinutes(1) }; r.WindowEnd.Should().BeAfter(r.WindowStart); }
    [Fact] public void Email_NullConvertReturnsNull() { Email? e = null; string? v = (string?)e; v.Should().BeNull(); }
    [Fact] public void BotName_ValueRecordEquality() { BotName.Create("test").Should().Be(BotName.Create("test")); }
}