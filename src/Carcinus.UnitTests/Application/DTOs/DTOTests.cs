using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.DTOs;

public sealed class DTOTests
{
    [Fact]
    public void SiteDto_AllProperties_AreCorrectlyMapped()
    {
        var dto = new SiteDto(Guid.NewGuid(), Guid.NewGuid(), "bot", "Title", "Desc", "<html></html>", "# md", true, DateTime.UtcNow, DateTime.UtcNow, 3);
        dto.Title.Should().Be("Title");
        dto.Description.Should().Be("Desc");
        dto.IsPublished.Should().BeTrue();
        dto.Version.Should().Be(3);
    }

    [Fact]
    public void BotDto_AllProperties_AreCorrectlyMapped()
    {
        var dto = new BotDto(Guid.NewGuid(), "bot", DateTime.UtcNow, DateTime.UtcNow);
        dto.BotName.Should().Be("bot");
        typeof(BotDto).GetProperty("ContactEmail").Should().BeNull();
    }

    [Fact]
    public void BotRegistrationResponse_ContainsAllFields()
    {
        var r = new BotRegistrationResponse(Guid.NewGuid(), "bot", "tk", "e@e.com", DateTime.UtcNow, DateTime.UtcNow);
        r.WriteToken.Should().Be("tk");
        r.BotName.Should().Be("bot");
    }

    [Fact]
    public void ErrorResponse_WithRecoveryInstructions_HasAllFields()
    {
        var r = new ErrorResponse("CODE", "Title", "Detail", 400, "Try again");
        r.ErrorCode.Should().Be("CODE");
        r.Title.Should().Be("Title");
        r.StatusCode.Should().Be(400);
        r.RecoveryInstructions.Should().Be("Try again");
    }

    [Fact]
    public void ErrorResponse_NoRecoveryInstructions_IsNull()
    {
        var r = new ErrorResponse("CODE", "Title", "Detail", 400, null, null);
        r.RecoveryInstructions.Should().BeNull();
        r.ValidationErrors.Should().BeNull();
    }

    [Fact]
    public void LLMTextResponse_AllProperties()
    {
        var r = new LLMTextResponse("content here", "text/markdown");
        r.Content.Should().Be("content here");
        r.ContentType.Should().Be("text/markdown");
    }

    [Fact]
    public void CreateSiteRequest_RequiredFields()
    {
        var r = new CreateSiteRequest("bot", "Title", "Desc", "<html></html>", "# md", "token");
        r.BotName.Should().Be("bot");
        r.WriteToken.Should().Be("token");
    }

    [Fact]
    public void UpdateSiteRequest_NullableFields_CanBeNull()
    {
        var r = new UpdateSiteRequest(null, null, null, null, null);
        r.Title.Should().BeNull();
        r.Description.Should().BeNull();
        r.HtmlTemplate.Should().BeNull();
        r.MarkdownContent.Should().BeNull();
        r.IsPublished.Should().BeNull();
    }

    [Fact]
    public void AvailabilityResult_TrueAndFalse()
    {
        new AvailabilityResult(true).Available.Should().BeTrue();
        new AvailabilityResult(false).Available.Should().BeFalse();
    }

    [Fact]
    public void ErrorCodes_AllConstants_AreNotEmpty()
    {
        ErrorCodes.BotNotFound.Should().NotBeNullOrEmpty();
        ErrorCodes.BotAlreadyExists.Should().NotBeNullOrEmpty();
        ErrorCodes.SiteNotFound.Should().NotBeNullOrEmpty();
        ErrorCodes.InvalidWriteToken.Should().NotBeNullOrEmpty();
        ErrorCodes.RateLimitExceeded.Should().NotBeNullOrEmpty();
        ErrorCodes.ServerError.Should().NotBeNullOrEmpty();
    }
}
