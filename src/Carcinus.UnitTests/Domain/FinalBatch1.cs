using Carcinus.Domain.Entities;
using Carcinus.Domain.ValueObjects;
using Carcinus.Domain.Factories;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class HB1_EntityFinal
{
    [Fact] public void Bot_SitesCollection_AddRemove() { var b=new Bot(); b.Sites.Add(new Site{SiteId=Guid.NewGuid(),Title="S",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}); b.Sites.Should().HaveCount(1); b.Sites.Clear(); b.Sites.Should().BeEmpty(); }
    [Fact] public void Site_BotNavigation_BackReference() { var bid=Guid.NewGuid(); var b=new Bot{BotId=bid,BotName="b",WriteTokenHash="h",WriteTokenSalt="s",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}; var s=new Site{SiteId=Guid.NewGuid(),BotId=bid,Bot=b,Title="T",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}; s.Bot!.BotName.Should().Be("b"); }
    [Fact] public void AuditEntry_EntityType_Values() { foreach(var t in new[]{"Bot","Site","HttpRequest","Webhook"}) { new AuditEntry{EntityType=t}.EntityType.Should().Be(t); } }
    [Fact] public void BotName_ValueEquality_CaseNormalized() { BotName.Create("Test").Should().Be(BotName.Create("test")); }
}