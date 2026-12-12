using Carcinus.Domain.Entities;
using Carcinus.Domain.Factories;
using Carcinus.Domain.Specifications;
using FluentAssertions;
using DomainSiteFactory = Carcinus.Domain.Factories.SiteFactory;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class R33_FactoryEdgeMax
{
    [Fact] public void BotFactory_Create_SitesCollectionEmpty() { BotFactory.Create("b","e","h","s").Sites.Should().NotBeNull().And.BeEmpty(); }
    [Fact] public void BotFactory_ResetToken_HashAndSaltChanged() { var b=new Bot{BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="oh",WriteTokenSalt="os",UpdatedUtc=DateTime.UtcNow.AddDays(-1)}; BotFactory.ResetToken(b,"nh","ns"); b.WriteTokenHash.Should().Be("nh"); b.WriteTokenSalt.Should().Be("ns"); }
    [Fact] public void SiteFactory_ApplyUpdate_OnlyUpdateWhatChanged() { var s=DomainSiteFactory.Create(Guid.NewGuid(),"Orig","OrigDesc","<o></o>","#o"); DomainSiteFactory.ApplyUpdate(s,null,"NewDesc",null,null,null); s.Title.Should().Be("Orig"); s.Description.Should().Be("NewDesc"); }
    [Fact] public void SiteFactory_ApplyUpdate_SetsIsPublished() { var s=DomainSiteFactory.Create(Guid.NewGuid(),"T","D","<></>",null); s.IsPublished.Should().BeFalse(); DomainSiteFactory.ApplyUpdate(s,null,null,null,null,true); s.IsPublished.Should().BeTrue(); }
}

public sealed class R34_SpecEdgeMax
{
    [Fact] public void ValidBotName_SingleChar_False() { BotSpecifications.ValidBotName.IsSatisfiedBy("a").Should().BeFalse(); }
    [Fact] public void ValidBotName_AllUppercase_False() { BotSpecifications.ValidBotName.IsSatisfiedBy("UPPER").Should().BeFalse(); }
    [Fact] public void ValidBotName_WithUnderscore_False() { BotSpecifications.ValidBotName.IsSatisfiedBy("bot_name").Should().BeFalse(); }
    [Fact] public void ValidBotName_WithDot_False() { BotSpecifications.ValidBotName.IsSatisfiedBy("bot.name").Should().BeFalse(); }
    [Fact] public void IsNotEmpty_Null_False() { BotSpecifications.IsNotEmpty.IsSatisfiedBy(null!).Should().BeFalse(); }
    [Fact] public void IsNotEmpty_Empty_False() { BotSpecifications.IsNotEmpty.IsSatisfiedBy("").Should().BeFalse(); }
    [Fact] public void IsNotEmpty_Valid_True() { BotSpecifications.IsNotEmpty.IsSatisfiedBy("abc").Should().BeTrue(); }
}
