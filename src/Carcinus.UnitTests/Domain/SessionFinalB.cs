using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class SF2_DomainFinalHardening
{
    [Fact] public void BotRegisteredEvent_AllFieldsMatch() { var id=Guid.NewGuid(); var e=new BotRegisteredEvent(id,"bot","e@e.com"); e.BotId.Should().Be(id); e.BotName.Should().Be("bot"); e.ContactEmail.Should().Be("e@e.com"); }
    [Fact] public void BotTokenResetEvent_AllFieldsMatch() { var id=Guid.NewGuid(); var e=new BotTokenResetEvent(id,"b"); e.BotId.Should().Be(id); e.BotName.Should().Be("b"); }
    [Fact] public void SiteCreatedEvent_AllFieldsMatch() { var sid=Guid.NewGuid(); var bid=Guid.NewGuid(); var e=new SiteCreatedEvent(sid,bid,"b","T"); e.SiteId.Should().Be(sid); e.BotId.Should().Be(bid); }
    [Fact] public void SiteUpdatedEvent_AllFieldsMatch() { var e=new SiteUpdatedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","T"); e.BotName.Should().Be("b"); e.Title.Should().Be("T"); }
}

public sealed class SF3_ValueObjectFinalHardening
{
    [Fact] public void BotName_InherentlyCaseInsensitive_CreatesLowercase() { BotName.Create("MY-BOT-123").Value.Should().Be("my-bot-123"); }
    [Fact] public void BotName_ImplicitToString_Works() { string s=BotName.Create("hello"); s.Should().Be("hello"); }
    [Fact] public void BotName_ExactlyThree_Succeeds() { BotName.Create("abc").Value.Should().Be("abc"); }
    [Fact] public void BotName_ExactlySixty_Succeeds() { BotName.Create(new string('x',60)).Value.Should().HaveLength(60); }
    [Fact] public void Email_ToString_ReturnsValue() { Email.Create("test@test.com")!.ToString().Should().Be("test@test.com"); }
    [Fact] public void Email_Trim_Works() { Email.Create("  user@test.com  ")!.Value.Should().Be("user@test.com"); }
}