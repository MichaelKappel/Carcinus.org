using Carcinus.Domain.Entities;
using Carcinus.Application.DTOs;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class ProdR24_EntityFinalHardening
{
    [Fact] public void Bot_ContactEmail_Whitespace() { var b = new Bot { ContactEmail = "  bot@test.com  " }; b.ContactEmail.Should().Be("  bot@test.com  "); }
    [Fact] public void Site_Description_MaxLength() { var s = new Site { Description = new string('D',2048) }; s.Description!.Length.Should().Be(2048); }
    [Fact] public void AuditEntry_ActorId_MaxLength() { var a = new AuditEntry { ActorId = new string('A',256) }; a.ActorId!.Length.Should().Be(256); }
    [Fact] public void AuditEntry_UserAgent_MaxLength() { var a = new AuditEntry { UserAgent = new string('U',512) }; a.UserAgent!.Length.Should().Be(512); }
    [Fact] public void WebhookSubscription_EventTypes_EmptyString() { var w = new WebhookSubscription { EventTypes = "" }; w.GetEventArray().Should().BeEmpty(); }
    [Fact] public void WebhookSubscription_EventTypes_WhitespaceOnly() { var w = new WebhookSubscription { EventTypes = "  ,  " }; w.GetEventArray().Should().BeEmpty(); }
}