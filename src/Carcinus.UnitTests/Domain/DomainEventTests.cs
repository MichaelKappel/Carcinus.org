using Carcinus.Domain.Events;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class DomainEventTests
{
    [Fact] public void BotRegistered_CapturesAllFields() { var e = new BotRegisteredEvent(Guid.NewGuid(), "bot", "e@e.com"); e.BotName.Should().Be("bot"); e.ContactEmail.Should().Be("e@e.com"); }
    [Fact] public void BotRegistered_EmailCanBeNull() { var e = new BotRegisteredEvent(Guid.NewGuid(), "bot", null); e.ContactEmail.Should().BeNull(); }
    [Fact] public void BotTokenReset_CapturesFields() { var id = Guid.NewGuid(); var e = new BotTokenResetEvent(id, "bot"); e.BotId.Should().Be(id); e.BotName.Should().Be("bot"); }
    [Fact] public void SiteCreated_CapturesAll() { var sid = Guid.NewGuid(); var bid = Guid.NewGuid(); var e = new SiteCreatedEvent(sid, bid, "bot", "Title"); e.SiteId.Should().Be(sid); e.BotId.Should().Be(bid); e.Title.Should().Be("Title"); }
    [Fact] public void SiteUpdated_CapturesAll() { var e = new SiteUpdatedEvent(Guid.NewGuid(), Guid.NewGuid(), "bot", "New"); e.BotName.Should().Be("bot"); e.Title.Should().Be("New"); }
    [Fact] public void SitePublished_CapturesAll() { var e = new SitePublishedEvent(Guid.NewGuid(), Guid.NewGuid(), "b", "T"); e.BotName.Should().Be("b"); e.Title.Should().Be("T"); }
    [Fact] public void SiteDeleted_CapturesAll() { var e = new SiteDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), "b", "T"); e.BotName.Should().Be("b"); e.Title.Should().Be("T"); }
}