using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class R30_ValueObjectMaxHardening
{
    [Fact] public void BotName_Reserved_AllReservedNames() { foreach(var n in new[]{"api","admin","www","public","sites","status","login","health","terms","assets","index"}) { var a=()=>BotName.Create(n); a.Should().Throw<ArgumentException>(); } }
    [Fact] public void BotName_TooShort_TwoChars() { var a=()=>BotName.Create("ab"); a.Should().Throw<ArgumentException>(); }
    [Fact] public void BotName_TooShort_OneChar() { var a=()=>BotName.Create("a"); a.Should().Throw<ArgumentException>(); }
    [Fact] public void Email_NullValue_ReturnsNull() { ((string?)Email.Create(null)).Should().BeNull(); }
    [Fact] public void Email_Whitespace_ReturnsNull() { Email.Create("   ").Should().BeNull(); }
    [Fact] public void Email_Valid_WithSubdomain() { Email.Create("user@sub.domain.com")!.Value.Should().Be("user@sub.domain.com"); }
    [Fact] public void Email_Valid_WithPlusTag() { Email.Create("user+bot@domain.com")!.Value.Should().Be("user+bot@domain.com"); }
}

public sealed class R31_DomainEventMaxHardening
{
    [Fact] public void BotRegistered_NullEmail() { var e=new BotRegisteredEvent(Guid.NewGuid(),"b",null); e.ContactEmail.Should().BeNull(); }
    [Fact] public void BotRegistered_EmptyEmail() { var e=new BotRegisteredEvent(Guid.NewGuid(),"b",""); e.ContactEmail.Should().Be(""); }
    [Fact] public void SiteDeleted_CapturesTitle() { var e=new SiteDeletedEvent(Guid.NewGuid(),Guid.NewGuid(),"bot","DeletedSite"); e.Title.Should().Be("DeletedSite"); e.BotName.Should().Be("bot"); }
    [Fact] public void SitePublished_PreservesBotId() { var bid=Guid.NewGuid(); var e=new SitePublishedEvent(Guid.NewGuid(),bid,"b","T"); e.BotId.Should().Be(bid); }
    [Fact] public void SiteUpdated_PreservesBotName() { var e=new SiteUpdatedEvent(Guid.NewGuid(),Guid.NewGuid(),"botname","T"); e.BotName.Should().Be("botname"); }
}