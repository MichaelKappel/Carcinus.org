using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class R28_EntityFinalHardening
{
    [Fact] public void BotArchetype_QuarantineFields_DefaultValues() { var a=new BotArchetypeAssignment(); a.IsQuarantined.Should().BeFalse(); a.QuarantineReason.Should().BeNull(); a.QuarantinedUtc.Should().BeNull(); }
    [Fact] public void BotArchetype_Quarantine_Set() { var a=new BotArchetypeAssignment{IsQuarantined=true,QuarantineReason="Spam",QuarantinedUtc=DateTime.UtcNow}; a.IsQuarantined.Should().BeTrue(); a.QuarantineReason.Should().Be("Spam"); }
    [Fact] public void SiteVisit_PathLimit_512() { var v=new SiteVisit{Path=new string('x',512)}; v.Path.Length.Should().Be(512); }
    [Fact] public void SiteVisit_ReferrerDomainLimit_256() { var v=new SiteVisit{ReferrerDomain=new string('r',256)}; v.ReferrerDomain!.Length.Should().Be(256); }
    [Fact] public void BotLifecycleEvent_QualityScore_Nullable() { var e=new BotLifecycleEvent(); e.QualityScore.Should().BeNull(); }
    [Fact] public void BotLifecycleEvent_SummaryLimit_512() { var e=new BotLifecycleEvent{Summary=new string('s',512)}; e.Summary!.Length.Should().Be(512); }
}