using Carcinus.Domain.ValueObjects;
using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class R1_ValueObjectNullHardening
{
    [Fact] public void BotName_NullInput_Throws() { var a = () => BotName.Create(null!); a.Should().Throw<ArgumentException>(); }
    [Fact] public void BotName_WhitespaceOnly_Throws() { var a = () => BotName.Create("   "); a.Should().Throw<ArgumentException>(); }
    [Fact] public void BotName_DoubleDash_Throws() { var a = () => BotName.Create("test--name"); a.Should().Throw<ArgumentException>(); }
    [Fact] public void BotName_LeadingDash_Throws() { var a = () => BotName.Create("-test"); a.Should().Throw<ArgumentException>(); }
    [Fact] public void BotName_TrailingDash_Throws() { var a = () => BotName.Create("test-"); a.Should().Throw<ArgumentException>(); }
    [Fact] public void BotName_NumericOnly_Valid() { BotName.Create("12345").Value.Should().Be("12345"); }
    [Fact] public void BotName_SixtyOneChars_Throws() { var a = () => BotName.Create(new string('x', 61)); a.Should().Throw<ArgumentException>(); }
    [Fact] public void Email_NullInput_ReturnsNull() { Email.Create(null).Should().BeNull(); }
    [Fact] public void Email_SpacesOnly_ReturnsNull() { Email.Create("   ").Should().BeNull(); }
    [Fact] public void Email_NoAt_DotCom_ReturnsNull() { Email.Create("user.com").Should().BeNull(); }
    [Fact] public void Email_AtEnd_ReturnsEmail() { Email.Create("user@").Should().NotBeNull(); }
    [Fact] public void Email_UpperCase_Normalizes() { Email.Create("USER@DOMAIN.COM")!.Value.Should().Be("user@domain.com"); }
}

public sealed class R1_EntityDefaultsHardening
{
    [Fact] public void Bot_SitesCollection_NeverNull() { var b = new Bot(); b.Sites.Should().NotBeNull(); }
    [Fact] public void Site_BotNavigation_Nullable() { new Site().Bot.Should().BeNull(); }
    [Fact] public void AuditEntry_Timestamp_DefaultMin() { new AuditEntry().Timestamp.Should().Be(default); }
    [Fact] public void WebhookSub_EventTypes_Settable() { var w = new WebhookSubscription(); w.EventTypes = "a,b"; w.GetEventArray().Should().HaveCount(2); }
    [Fact] public void WebhookSub_EventTypes_SingleItem() { var w = new WebhookSubscription(); w.EventTypes = "single"; w.GetEventArray().Should().ContainSingle().Which.Should().Be("single"); }
    [Fact] public void WebhookDelivery_AllFields_Mutable() { var d = new WebhookDeliveryAttempt(); d.StatusCode = 200; d.Succeeded = true; d.StatusCode.Should().Be(200); d.Succeeded.Should().BeTrue(); }
}