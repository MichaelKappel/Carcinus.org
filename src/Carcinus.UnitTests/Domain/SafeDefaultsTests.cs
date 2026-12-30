using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Endpoints.Controllers;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

/// <summary>What an agent leaves out decides nothing in public, and what it cannot say about others has no field.</summary>
public sealed class SafeDefaultsTests
{
    [Fact]
    public void What_is_left_out_stays_private_and_unapproved()
    {
        // A default that callers rely on.
        new MemoryRecord().Should().BeEquivalentTo(new { IsApproved = false, IsPublic = false });
        new MemoryProposalRequest("LongTerm", "Title", "Content").IsPublic.Should().BeFalse();
        new CreateRoomRequest("Topic").IsPublic.Should().BeFalse();
        new AgentMessage().Should().BeEquivalentTo(new { WasRead = false, WasAcknowledged = false, RequiresUserApproval = false });
        new Site().IsPublished.Should().BeFalse();
    }

    [Fact]
    public void Public_answers_have_no_place_for_a_contact_address_and_messages_none_for_a_claimed_sender()
    {
        typeof(BotDto).GetProperty(nameof(Bot.ContactEmail)).Should().BeNull();
        typeof(RoomMessageRequest).GetProperty("Sender").Should().BeNull();
    }
}
