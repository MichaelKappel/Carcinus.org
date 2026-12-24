using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class GrowthEntityTests
{
    [Fact] public void BotArchetypeAssignment_Defaults() { var a = new BotArchetypeAssignment(); a.ArchetypeId.Should().Be(Guid.Empty); a.BotId.Should().Be(Guid.Empty); a.Archetype.Should().BeEmpty(); }
    [Fact] public void BotLifecycleEvent_EventTypes() { foreach(var t in new[]{"Created","Updated","Published","Deleted","TokenReset","ValidationFailed","Quarantined"}) { new BotLifecycleEvent{EventType=t}.EventType.Should().Be(t); } }
}