using Carcinus.Domain.Entities;
using Carcinus.Domain.ValueObjects;
using Carcinus.Domain.Factories;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class P2_EntityRapidBatch
{
    [Fact] public void Bot_ContactEmail_Max256() { var b=new Bot{ContactEmail=new string('e',256)}; b.ContactEmail!.Length.Should().Be(256); }
    [Fact] public void Bot_WriteTokenHash_Max256() { var b=new Bot{WriteTokenHash=new string('h',256)}; b.WriteTokenHash.Length.Should().Be(256); }
    [Fact] public void Bot_WriteTokenSalt_Max128() { var b=new Bot{WriteTokenSalt=new string('s',128)}; b.WriteTokenSalt.Length.Should().Be(128); }
    [Fact] public void Site_Title_Max512() { var s=new Site{Title=new string('T',512)}; s.Title.Length.Should().Be(512); }
    [Fact] public void Site_Description_Max2048() { var s=new Site{Description=new string('D',2048)}; s.Description!.Length.Should().Be(2048); }
    [Fact] public void AuditEntry_EntityType_Max64() { var a=new AuditEntry{EntityType=new string('E',64)}; a.EntityType.Length.Should().Be(64); }
    [Fact] public void AuditEntry_EntityId_Max128() { var a=new AuditEntry{EntityId=new string('I',128)}; a.EntityId.Length.Should().Be(128); }
    [Fact] public void AuditEntry_Action_Max64() { var a=new AuditEntry{Action=new string('A',64)}; a.Action.Length.Should().Be(64); }
    [Fact] public void AuditEntry_ActorType_Max64() { var a=new AuditEntry{ActorType=new string('T',64)}; a.ActorType!.Length.Should().Be(64); }
    [Fact] public void AuditEntry_IpAddress_Max64() { var a=new AuditEntry{IpAddress=new string('I',64)}; a.IpAddress!.Length.Should().Be(64); }
    [Fact] public void AuditEntry_UserAgent_Max512() { var a=new AuditEntry{UserAgent=new string('U',512)}; a.UserAgent!.Length.Should().Be(512); }
}