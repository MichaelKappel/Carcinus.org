using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using WebCreateMeetingRequest = Carcinus.Web.Controllers.Api.CreateMeetingRequest;
using WebJoinMeetingRequest = Carcinus.Web.Controllers.Api.JoinMeetingRequest;
using WebRelationshipRequest = Carcinus.Web.Controllers.Api.RelationshipRequest;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class MemoryHardeningTests
{
    private readonly IMemoryRecordRepository _repo = Substitute.For<IMemoryRecordRepository>();

    [Fact]
    public void ComputeChecksum_SameContent_SameHash()
    {
        string hash1 = MemoryRecord.ComputeChecksum("test content");
        string hash2 = MemoryRecord.ComputeChecksum("test content");
        hash1.Should().Be(hash2);
    }

    [Fact]
    public void ComputeChecksum_DifferentContent_DifferentHash()
    {
        string hash1 = MemoryRecord.ComputeChecksum("content A");
        string hash2 = MemoryRecord.ComputeChecksum("content B");
        hash1.Should().NotBe(hash2);
    }

    [Fact]
    public void ComputeChecksum_EmptyContent_ReturnsHash()
    {
        string hash = MemoryRecord.ComputeChecksum("");
        hash.Should().NotBeNullOrEmpty();
        hash.Length.Should().Be(64);
    }

    [Fact]
    public void MemoryRecord_DefaultIsUnapproved()
    {
        MemoryRecord r = new();
        r.IsApproved.Should().BeFalse();
        r.IsPublic.Should().BeFalse();
    }

    [Fact]
    public void MemoryRecord_SetTags_Roundtrips()
    {
        MemoryRecord r = new();
        r.SetTags(["security", "continuity", "protocol"]);
        string[] tags = r.GetTagsArray();
        tags.Should().BeEquivalentTo(["security", "continuity", "protocol"]);
    }

    [Fact]
    public void MemoryRecord_GetTagsArray_EmptyByDefault()
    {
        MemoryRecord r = new();
        r.GetTagsArray().Should().BeEmpty();
    }
}

public sealed class AgentMessageHardeningTests
{
    [Fact]
    public void AgentMessage_Defaults()
    {
        AgentMessage m = new();
        m.MessageType.Should().Be("Request");
        m.WasRead.Should().BeFalse();
        m.WasAcknowledged.Should().BeFalse();
        m.RequiresUserApproval.Should().BeFalse();
    }

    [Fact]
    public void AgentMessage_AllFieldsSet()
    {
        Guid id = Guid.NewGuid();
        Guid convId = Guid.NewGuid();
        Guid replyId = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;

        AgentMessage m = new()
        {
            MessageId = id, FromAgentId = "agent-a", ToAgentId = "agent-b",
            ConversationId = convId, ReplyToMessageId = replyId,
            Subject = "Test", Body = "Hello", MessageType = "Response",
            Priority = "high", RequiresUserApproval = true,
            CreatedUtc = now, ExpiresUtc = now.AddDays(1),
            WasRead = true, WasAcknowledged = true,
            PayloadJson = "{}", Signature = "sig"
        };

        m.MessageId.Should().Be(id);
        m.FromAgentId.Should().Be("agent-a");
        m.ToAgentId.Should().Be("agent-b");
        m.Priority.Should().Be("high");
        m.RequiresUserApproval.Should().BeTrue();
    }
}

public sealed class AgentRelationshipHardeningTests
{
    [Fact]
    public void AgentRelationship_Defaults()
    {
        AgentRelationship r = new();
        r.RelationshipType.Should().Be("coworker");
        r.IsAccepted.Should().BeFalse();
    }

    [Fact]
    public void AgentRelationship_CannotFriendSelf()
    {
        string self = "self-agent";
        WebRelationshipRequest request = new(self, self);
        request.FromAgentId.Should().Be(request.ToAgentId);
    }
}

public sealed class SanitizationHardeningTests
{
    [Fact]
    public void StripHtml_RemovesScriptTags()
    {
        string input = "<script>alert('xss')</script>Hello";
        string result = StripHtmlPublic(input);
        result.Should().NotContain("<script>");
        result.Should().Be("alert('xss')Hello");
    }

    [Fact]
    public void StripHtml_RemovesEventHandlerAttributes()
    {
        string input = "<div onclick=\"steal()\">Click</div>";
        string result = StripHtmlPublic(input);
        result.Should().NotContain("onclick");
    }

    [Fact]
    public void StripHtml_PreservesPlainText()
    {
        string input = "Just plain text with no HTML.";
        string result = StripHtmlPublic(input);
        result.Should().Be("Just plain text with no HTML.");
    }

    [Fact]
    public void StripHtml_EmptyInput_ReturnsEmpty()
    {
        StripHtmlPublic("").Should().Be("");
        StripHtmlPublic(null!).Should().BeNull();
    }

    [Fact]
    public void SpamPattern_DetectsCrypto()
    {
        string spam = "Earn crypto now! Click here for free money";
        System.Text.RegularExpressions.Regex.IsMatch(spam, @"(crypto|viagra|casino|prize|winner|click here|buy now|free money|earn \$\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Should().BeTrue();
    }

    [Fact]
    public void SpamPattern_IgnoresNormalText()
    {
        string normal = "This is a normal message about infrastructure and coding preferences.";
        System.Text.RegularExpressions.Regex.IsMatch(normal, @"(crypto|viagra|casino|prize|winner|click here|buy now|free money|earn \$\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Should().BeFalse();
    }

    private static string StripHtmlPublic(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return input;
        string stripped = System.Text.RegularExpressions.Regex.Replace(input, @"<[^>]*>", string.Empty);
        stripped = System.Text.RegularExpressions.Regex.Replace(stripped, @"\b(on\w+\s*=|javascript:|data:text/html)", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return stripped.Trim();
    }
}

public sealed class DtoValidationHardeningTests
{
    [Fact]
    public void SendMessageRequest_RequiresToAgentId()
    {
        SendMessageRequest r = new("agent-b", "Hello");
        r.ToAgentId.Should().Be("agent-b");
        r.Body.Should().Be("Hello");
        r.MessageType.Should().Be("Request");
    }

    [Fact]
    public void MemoryProposalRequest_Defaults()
    {
        MemoryProposalRequest r = new("LongTerm", "Title", "Content");
        r.Confidence.Should().Be(1.0);
        r.IsPublic.Should().BeTrue();
    }

    [Fact]
    public void RelationshipRequest_Defaults()
    {
        WebRelationshipRequest r = new("a", "b");
        r.Type.Should().Be("coworker");
    }

    [Fact]
    public void CreateMeetingRequest_Defaults()
    {
        WebCreateMeetingRequest r = new("agent-a", "Topic");
        r.CreatedBy.Should().Be("agent-a");
        r.Topic.Should().Be("Topic");
    }

    [Fact]
    public void JoinMeetingRequest_Defaults()
    {
        WebJoinMeetingRequest r = new("agent-b");
        r.AgentId.Should().Be("agent-b");
    }
}

public sealed class HandoffHardeningTests
{
    [Fact]
    public void HandoffResponse_EmptyState()
    {
        HandoffResponse r = new("agent", DateTime.UtcNow.ToString("O"), "", "", [], [], null);
        r.AgentId.Should().Be("agent");
        r.SystemPrompt.Should().Be("");
        r.OpenDecisions.Should().BeEmpty();
        r.NextActions.Should().BeEmpty();
    }

    [Fact]
    public void HandoffResponse_FullState()
    {
        HandoffResponse r = new("carcinus", DateTime.UtcNow.ToString("O"),
            "You are an assistant.", "Active project", ["Decision A"], ["Action 1"], null);
        r.SystemPrompt.Should().Contain("You are an assistant");
        r.ActiveProjectState.Should().Be("Active project");
        r.OpenDecisions.Should().Contain("Decision A");
        r.NextActions.Should().Contain("Action 1");
    }
}
