using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Entities;

public sealed class AuditEntryEntityTests
{
    [Fact]
    public void AuditId_DefaultValue_IsEmptyGuid()
    {
        var entry = new AuditEntry();
        entry.AuditId.Should().Be(Guid.Empty);
    }

    [Fact]
    public void AuditId_SetAndGet_Works()
    {
        var id = Guid.NewGuid();
        var entry = new AuditEntry { AuditId = id };
        entry.AuditId.Should().Be(id);
    }

    [Fact]
    public void EntityType_DefaultValue_IsEmptyString()
    {
        var entry = new AuditEntry();
        entry.EntityType.Should().BeEmpty();
    }

    [Fact]
    public void EntityType_SetAndGet_Works()
    {
        var entry = new AuditEntry { EntityType = "Bot" };
        entry.EntityType.Should().Be("Bot");
    }

    [Fact]
    public void EntityId_DefaultValue_IsEmptyString()
    {
        var entry = new AuditEntry();
        entry.EntityId.Should().BeEmpty();
    }

    [Fact]
    public void EntityId_SetAndGet_Works()
    {
        var entry = new AuditEntry { EntityId = "abc-123" };
        entry.EntityId.Should().Be("abc-123");
    }

    [Fact]
    public void Action_DefaultValue_IsEmptyString()
    {
        var entry = new AuditEntry();
        entry.Action.Should().BeEmpty();
    }

    [Fact]
    public void Action_SetAndGet_Works()
    {
        var entry = new AuditEntry { Action = "Create" };
        entry.Action.Should().Be("Create");
    }

    [Fact]
    public void ActorId_DefaultValue_IsNull()
    {
        var entry = new AuditEntry();
        entry.ActorId.Should().BeNull();
    }

    [Fact]
    public void ActorId_SetAndGet_Works()
    {
        var entry = new AuditEntry { ActorId = "bot-user" };
        entry.ActorId.Should().Be("bot-user");
    }

    [Fact]
    public void ActorType_DefaultValue_IsNull()
    {
        var entry = new AuditEntry();
        entry.ActorType.Should().BeNull();
    }

    [Fact]
    public void ActorType_SetAndGet_Works()
    {
        var entry = new AuditEntry { ActorType = "Bot" };
        entry.ActorType.Should().Be("Bot");
    }

    [Fact]
    public void PreviousState_DefaultValue_IsNull()
    {
        var entry = new AuditEntry();
        entry.PreviousState.Should().BeNull();
    }

    [Fact]
    public void PreviousState_SetAndGet_Works()
    {
        var entry = new AuditEntry { PreviousState = "{\"title\":\"old\"}" };
        entry.PreviousState.Should().Be("{\"title\":\"old\"}");
    }

    [Fact]
    public void NewState_DefaultValue_IsNull()
    {
        var entry = new AuditEntry();
        entry.NewState.Should().BeNull();
    }

    [Fact]
    public void NewState_SetAndGet_Works()
    {
        var entry = new AuditEntry { NewState = "{\"title\":\"new\"}" };
        entry.NewState.Should().Be("{\"title\":\"new\"}");
    }

    [Fact]
    public void IpAddress_DefaultValue_IsNull()
    {
        var entry = new AuditEntry();
        entry.IpAddress.Should().BeNull();
    }

    [Fact]
    public void IpAddress_SetAndGet_Works()
    {
        var entry = new AuditEntry { IpAddress = "127.0.0.1" };
        entry.IpAddress.Should().Be("127.0.0.1");
    }

    [Fact]
    public void UserAgent_DefaultValue_IsNull()
    {
        var entry = new AuditEntry();
        entry.UserAgent.Should().BeNull();
    }

    [Fact]
    public void UserAgent_SetAndGet_Works()
    {
        var entry = new AuditEntry { UserAgent = "TestAgent/1.0" };
        entry.UserAgent.Should().Be("TestAgent/1.0");
    }

    [Fact]
    public void Timestamp_SetAndGet_Works()
    {
        var now = DateTime.UtcNow;
        var entry = new AuditEntry { Timestamp = now };
        entry.Timestamp.Should().Be(now);
    }

    [Theory]
    [InlineData("Site")]
    [InlineData("Bot")]
    [InlineData("HttpRequest")]
    public void EntityType_AllExpectedValues_AreAccepted(string entityType)
    {
        var entry = new AuditEntry { EntityType = entityType };
        entry.EntityType.Should().Be(entityType);
    }

    [Theory]
    [InlineData("Create")]
    [InlineData("Update")]
    [InlineData("Delete")]
    [InlineData("Register")]
    [InlineData("ResetToken")]
    [InlineData("Publish")]
    public void Action_AllExpectedValues_AreAccepted(string action)
    {
        var entry = new AuditEntry { Action = action };
        entry.Action.Should().Be(action);
    }
}
