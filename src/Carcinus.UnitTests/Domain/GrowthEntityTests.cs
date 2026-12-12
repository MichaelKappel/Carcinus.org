using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class GrowthEntityTests
{
    [Fact] public void BotArchetypeAssignment_Defaults() { var a = new BotArchetypeAssignment(); a.ArchetypeId.Should().Be(Guid.Empty); a.BotId.Should().Be(Guid.Empty); a.Archetype.Should().BeEmpty(); }
    [Fact] public void SiteVisit_AllProperties() { var v = new SiteVisit { VisitId=Guid.NewGuid(),BotId=Guid.NewGuid(),Path="/public/test/",ReferrerDomain="github.com",IsCrawler=true,IsAsset=false,VisitedUtc=DateTime.UtcNow }; v.Path.Should().Be("/public/test/"); v.ReferrerDomain.Should().Be("github.com"); v.IsCrawler.Should().BeTrue(); }
    [Fact] public void SiteVisit_AssetFlag() { var v = new SiteVisit { IsAsset = true }; v.IsAsset.Should().BeTrue(); }
    [Fact] public void BotLifecycleEvent_EventTypes() { foreach(var t in new[]{"Created","Updated","Published","Deleted","TokenReset","ValidationFailed","Quarantined"}) { new BotLifecycleEvent{EventType=t}.EventType.Should().Be(t); } }
    [Fact] public void BotLifecycleEvent_QualityScore() { var e = new BotLifecycleEvent { QualityScore = 85 }; e.QualityScore.Should().Be(85); }
    [Fact] public void BotLifecycleEvent_Summary() { var e = new BotLifecycleEvent { Summary = "Profile updated with new capabilities" }; e.Summary.Should().Be("Profile updated with new capabilities"); }
}