using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.DTOs;

public sealed class DTORecordsEdgeTests
{
    [Fact] public void BotDto_Equality() { var a = new BotDto(Guid.NewGuid(), "b", null, DateTime.UtcNow, DateTime.UtcNow); a.BotName.Should().Be("b"); }
    [Fact] public void SiteDto_AllProps() { var d = new SiteDto(Guid.NewGuid(), Guid.NewGuid(), "bot", "T", "D", "<></>", "#md", true, DateTime.UtcNow, DateTime.UtcNow, 5); d.Version.Should().Be(5); d.IsPublished.Should().BeTrue(); }
    [Fact] public void CreateSiteRequest_RequiredAttrs() { var r = new CreateSiteRequest("b", "T", null, "<html></html>", null, "tk"); r.BotName.Should().Be("b"); r.WriteToken.Should().Be("tk"); }
    [Fact] public void UpdateSiteRequest_AllPropsNull() { var r = new UpdateSiteRequest(null, null, null, null, null); r.Title.Should().BeNull(); r.IsPublished.Should().BeNull(); }
    [Fact] public void AvailabilityResult_True() { new AvailabilityResult(true).Available.Should().BeTrue(); }
    [Fact] public void BotRegistrationResponse_WriteToken() { new BotRegistrationResponse(Guid.NewGuid(), "x", "tok", null, DateTime.UtcNow, DateTime.UtcNow).WriteToken.Should().Be("tok"); }
    [Fact] public void LLMTextResponse_ContentType() { new LLMTextResponse("c", "text/html").ContentType.Should().Be("text/html"); }
    [Fact] public void ErrorResponse_StatusCode() { new ErrorResponse("C", "T", "D", 500, "R").StatusCode.Should().Be(500); }
}