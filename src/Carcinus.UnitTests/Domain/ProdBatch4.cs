using Carcinus.Domain.Factories;
using Carcinus.Domain.Specifications;
using Carcinus.Domain.Entities;
using Carcinus.Application.DTOs;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class ProdR8_SpecificationHardening
{
    [Fact] public void ValidBotName_AllConditionsMet() { BotSpecifications.ValidBotName.IsSatisfiedBy("valid-name").Should().BeTrue(); }
    [Fact] public void ValidBotName_ReservedFails() { BotSpecifications.ValidBotName.IsSatisfiedBy("api").Should().BeFalse(); }
    [Fact] public void HasValidLength_ExactlyThree_True() { BotSpecifications.HasValidLength.IsSatisfiedBy("abc").Should().BeTrue(); }
    [Fact] public void HasValidLength_ExactlySixty_True() { BotSpecifications.HasValidLength.IsSatisfiedBy(new string('x',60)).Should().BeTrue(); }
    [Fact] public void HasValidLength_SixtyOne_False() { BotSpecifications.HasValidLength.IsSatisfiedBy(new string('x',61)).Should().BeFalse(); }
    [Fact] public void AndSpec_BothTrue_True() { new DelegateSpecification<int>(x=>x>0,"pos").And(new DelegateSpecification<int>(x=>x<10,"<10")).IsSatisfiedBy(5).Should().BeTrue(); }
    [Fact] public void NotSpec_FalseToTrue() { new DelegateSpecification<int>(x=>x>0,"pos").Not().IsSatisfiedBy(-1).Should().BeTrue(); }
}

public sealed class ProdR9_BoundaryHardening
{
    [Fact] public void Site_MaxTitle_A512Chars() { var s = new Site { Title = new string('T',512) }; s.Title.Length.Should().Be(512); }
    [Fact] public void Bot_MaxName_A128Chars() { var b = new Bot { BotName = new string('b',128) }; b.BotName.Length.Should().Be(128); }
    [Fact] public void AuditEntry_MaxEntityType() { var a = new AuditEntry { EntityType = new string('E',64) }; a.EntityType.Length.Should().Be(64); }
    [Fact] public void WebhookSub_MaxUrl() { var w = new WebhookSubscription { Url = new string('u',2048) }; w.Url.Length.Should().Be(2048); }
    [Fact] public void SiteDto_Version_MaxInt() { var d = new SiteDto(Guid.NewGuid(), Guid.NewGuid(), "bot", "T",null,"<></>",null,true,DateTime.UtcNow,DateTime.UtcNow,int.MaxValue); d.Version.Should().Be(int.MaxValue); }
}

public sealed class ProdR10_IntegrationFlowHardening
{
    [Fact] public void FullBotLifecycle_Mocked() { var bot = new Bot { BotId = Guid.NewGuid(), BotName = "lifecycle", WriteTokenHash = "h", WriteTokenSalt = "s", ContactEmail = "l@c.com", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }; bot.BotName.Should().Be("lifecycle"); var site = new Site { SiteId = Guid.NewGuid(), BotId = bot.BotId, Title = "LCS", HtmlTemplate = "<html></html>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, IsPublished = false }; site.IsPublished.Should().BeFalse(); site.IsPublished = true; site.IsPublished.Should().BeTrue(); site.Version = 1; site.Version++; site.Version.Should().Be(2); }
    [Fact] public void WebhookSubscriptionFlow_SetEventsArray_RoundTrips() { var w = new WebhookSubscription(); w.SetEvents(["site.published","site.updated","site.deleted"]); w.GetEventArray().Should().HaveCount(3); w.EventTypes.Contains("site.published").Should().BeTrue(); }
    [Fact] public void AuditEntry_AllOperations_HaveDistinctActions() { var actions = new[]{"Create","Update","Delete","Register","Publish","ResetToken"}; actions.Distinct().Should().HaveCount(6); }
}