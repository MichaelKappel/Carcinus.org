using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class P4_RapidBatch
{
    [Fact] public void BotRegisteredEvent_EmailNull() { new BotRegisteredEvent(Guid.NewGuid(),"b",null).ContactEmail.Should().BeNull(); }
    [Fact] public void BotRegisteredEvent_EmailEmpty() { new BotRegisteredEvent(Guid.NewGuid(),"b","").ContactEmail.Should().Be(""); }
    [Fact] public void SiteCreatedEvent_TitleMatch() { var e=new SiteCreatedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","MyTitle"); e.Title.Should().Be("MyTitle"); }
    [Fact] public void SiteUpdatedEvent_BotNameMatch() { new SiteUpdatedEvent(Guid.NewGuid(),Guid.NewGuid(),"botName","T").BotName.Should().Be("botName"); }
    [Fact] public void SitePublishedEvent_TitleMatch() { new SitePublishedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","PubTitle").Title.Should().Be("PubTitle"); }
    [Fact] public void SiteDeletedEvent_BotNameMatch() { new SiteDeletedEvent(Guid.NewGuid(),Guid.NewGuid(),"gone","Del").BotName.Should().Be("gone"); }
    [Fact] public void BotTokenResetEvent_BotNameMatch() { new BotTokenResetEvent(Guid.NewGuid(),"resetMe").BotName.Should().Be("resetMe"); }
    [Fact] public void BotName_TwoDash_Invalid() { var a=()=>BotName.Create("test--name"); a.Should().Throw<ArgumentException>(); }
    [Fact] public void BotName_SingleDash_Valid() { BotName.Create("test-name").Value.Should().Be("test-name"); }
    [Fact] public void Email_Create_Empty_ReturnsNull() { Email.Create("").Should().BeNull(); }
    [Fact] public void Email_Create_Null_ReturnsNull() { Email.Create(null).Should().BeNull(); }
    [Fact] public void Email_Create_SpacesOnly_ReturnsNull() { Email.Create("   ").Should().BeNull(); }
}