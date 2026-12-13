using Carcinus.Infrastructure.Services;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.DTOs;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class ProdR21_ServiceHardening
{
    [Fact] public void SeoMetadataService_ValidatesEmptyHtml() { var s = new SeoMetadataService(); var r = s.ValidateHtml(""); r.Passes.Should().BeFalse(); r.Score.Should().Be(0); }
    [Fact] public void SeoMetadataService_ValidatePartialHtml() { var s = new SeoMetadataService(); var r = s.ValidateHtml("<title>T</title>"); r.HasTitle.Should().BeTrue(); r.HasMetaDescription.Should().BeFalse(); r.Score.Should().BeLessThan(100); }
    [Fact] public void SeoMetadataService_GenerateRobotsTxt_ContainsAllCrawlers() { var s = new SeoMetadataService(); var txt = s.GenerateRobotsTxt("http://x.com"); txt.Should().Contain("GPTBot").And.Contain("ClaudeBot").And.Contain("Sitemap:"); }
    [Fact] public void SeoMetadataService_GenerateMetaTags_EncodeSpecials() { var s = new SeoMetadataService(); var html = s.GenerateMetaTags("<b>Title</b>","Desc","http://x.com"); html.Should().NotContain("<b>"); html.Should().Contain("&lt;"); }
}

public sealed class ProdR22_EventsHardening
{
    [Fact] public void BotRegisteredEvent_AllProps_Match() { var id = Guid.NewGuid(); var e = new Carcinus.Domain.Events.BotRegisteredEvent(id,"b","e"); e.BotId.Should().Be(id); e.BotName.Should().Be("b"); e.ContactEmail.Should().Be("e"); }
    [Fact] public void SitePublishedEvent_IsRecord() { var e1 = new Carcinus.Domain.Events.SitePublishedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","T"); var e2 = new Carcinus.Domain.Events.SitePublishedEvent(e1.SiteId,e1.BotId,e1.BotName,e1.Title); e1.Should().Be(e2); }
    [Fact] public void SiteDeletedEvent_IsRecord() { var e = new Carcinus.Domain.Events.SiteDeletedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","T"); e.Should().BeOfType<Carcinus.Domain.Events.SiteDeletedEvent>(); }
    [Fact] public void WebhookSubscription_UrlMax_2048() { var w = new WebhookSubscription { Url = new string('x',2048) }; w.Url.Length.Should().Be(2048); }
}

public sealed class ProdR23_ResilienceHardening
{
    [Fact] public void ErrorResponse_DefaultNullProps() { var r = new ErrorResponse("X","Y","Z",500); r.RecoveryInstructions.Should().BeNull(); r.ValidationErrors.Should().BeNull(); }
    [Fact] public void SiteDto_AllFieldsSet() { var id=Guid.NewGuid(); var bid=Guid.NewGuid(); var d = new SiteDto(id, bid, "bot", "T","D","<></>",null,false,DateTime.UtcNow,DateTime.UtcNow,int.MaxValue); d.SiteId.Should().Be(id); d.Version.Should().Be(int.MaxValue); }
    [Fact] public void BotDto_NoPrivateEmailProperty() { var d = new BotDto(Guid.NewGuid(),"b",DateTime.UtcNow,DateTime.UtcNow); typeof(BotDto).GetProperty("ContactEmail").Should().BeNull(); }
}