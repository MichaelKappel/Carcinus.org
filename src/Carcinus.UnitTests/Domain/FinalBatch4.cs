using Carcinus.Domain.Events;
using Carcinus.Application.DTOs;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class HB4_EventAndDtoFinal
{
    [Fact] public void AllEvents_NotNullBotName() { var e1=new BotRegisteredEvent(Guid.NewGuid(),"b","e"); var e2=new BotTokenResetEvent(Guid.NewGuid(),"b"); var e3=new SiteCreatedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","T"); var e4=new SiteUpdatedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","T"); var e5=new SitePublishedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","T"); var e6=new SiteDeletedEvent(Guid.NewGuid(),Guid.NewGuid(),"b","T"); e1.BotName.Should().Be("b"); e2.BotName.Should().Be("b"); e3.BotName.Should().Be("b"); e4.BotName.Should().Be("b"); e5.BotName.Should().Be("b"); e6.BotName.Should().Be("b"); }
    [Fact] public void SiteDto_AllBoolCombinations() { foreach(var p in new[]{true,false}) { new SiteDto(Guid.NewGuid(), Guid.NewGuid(), "bot", "T",null,"<></>",null,p,DateTime.UtcNow,DateTime.UtcNow,1).IsPublished.Should().Be(p); } }
    [Fact] public void ErrorResponse_AllStatusCodes() { foreach(var s in new[]{400,401,403,404,409,429,500}) { new ErrorResponse("C","T","D",s).StatusCode.Should().Be(s); } }
}