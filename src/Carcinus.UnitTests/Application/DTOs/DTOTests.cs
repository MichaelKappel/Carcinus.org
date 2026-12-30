using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.DTOs;

public sealed class DTOTests
{

    [Fact]
    public void BotDto_AllProperties_AreCorrectlyMapped()
    {
        BotDto dto = new BotDto(Guid.NewGuid(), "bot", DateTime.UtcNow, DateTime.UtcNow);
        dto.BotName.Should().Be("bot");
        typeof(BotDto).GetProperty("ContactEmail").Should().BeNull();
    }






}
