using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class SF15_FinalThree
{
    [Fact] public void Site_BotProperty_CanBeNull() { new Site().Bot.Should().BeNull(); }
    [Fact] public void Bot_ContactEmail_CanBeEmpty() { var b=new Bot{ContactEmail=""}; b.ContactEmail.Should().Be(""); }
    [Fact] public void WebhookSub_EventTypes_EmptyString_ReturnsEmptyArray() { var w=new WebhookSubscription{EventTypes=""}; w.GetEventArray().Should().BeEmpty(); }
}