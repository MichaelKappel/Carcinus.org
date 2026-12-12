using Carcinus.Domain.Entities;
using Carcinus.Domain.ValueObjects;
using FluentAssertions;
using System.Collections.Generic;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class R42_EntityCollectionFinal
{
    [Fact] public void Bot_Sites_AddMultiple() { var b=new Bot(); b.Sites.Add(new Site{SiteId=Guid.NewGuid(),Title="S1",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}); b.Sites.Add(new Site{SiteId=Guid.NewGuid(),Title="S2",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}); b.Sites.Should().HaveCount(2); }
    [Fact] public void Bot_Sites_Clear() { var b=new Bot(); b.Sites.Add(new Site{SiteId=Guid.NewGuid(),Title="S",HtmlTemplate="<></>",CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow}); b.Sites.Clear(); b.Sites.Should().BeEmpty(); }
    [Fact] public void WebhookSub_GetEventArray_Multiple() { var w=new WebhookSubscription(); w.SetEvents(["a","b","c"]); w.GetEventArray().Should().HaveCount(3).And.Contain(["a","b","c"]); }
    [Fact] public void WebhookSub_GetEventArray_WhitespaceEvents() { var w=new WebhookSubscription(); w.EventTypes=" a , b , c "; w.GetEventArray().Should().Contain(["a","b","c"]); }
    [Fact] public void WebhookDelivery_NullResponse() { var d=new WebhookDeliveryAttempt{ResponseBody=null}; d.ResponseBody.Should().BeNull(); }
    [Fact] public void AgentIdentity_AllowedIps_Multiple() { var id=new AgentIdentity{AllowedIps=["192.168.1.1","10.0.0.1"]}; id.AllowedIps.Should().HaveCount(2); }
}