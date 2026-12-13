using Carcinus.Application.Queries.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Bots;

public sealed class BotQueryExtendedTests
{
    [Fact]
    public async Task GetBotByBotName_WithEmail_OmitsEmail()
    {
        var r = Substitute.For<IBotRepository>();
        r.GetByBotNameAsync("b", default).Returns(new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = "e@e.com", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow });
        var h = new GetBotByBotNameQueryHandler(r);
        var result = await h.Handle(new GetBotByBotNameQuery { BotName = "b" }, default);
        System.Text.Json.JsonSerializer.Serialize(result).Should().NotContain("e@e.com").And.NotContain("ContactEmail");
    }

    [Fact]
    public async Task GetBotById_WithNoEmail_OmitsEmailProperty()
    {
        var r = Substitute.For<IBotRepository>();
        r.GetByIdAsync(Arg.Any<Guid>(), default).Returns(new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = null, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow });
        var h = new GetBotByIdQueryHandler(r);
        var result = await h.Handle(new GetBotByIdQuery { BotId = Guid.NewGuid() }, default);
        System.Text.Json.JsonSerializer.Serialize(result).Should().NotContain("ContactEmail");
    }

    [Fact]
    public async Task CheckAvailability_False_AvailableIsFalse()
    {
        var r = Substitute.For<IBotRepository>();
        r.ExistsAsync("taken", default).Returns(true);
        var h = new CheckBotAvailabilityQueryHandler(r);
        var result = await h.Handle(new CheckBotAvailabilityQuery { BotName = "taken" }, default);
        result.Available.Should().BeFalse();
    }

    [Fact]
    public async Task CheckAvailability_True_AvailableIsTrue()
    {
        var r = Substitute.For<IBotRepository>();
        r.ExistsAsync("free", default).Returns(false);
        var h = new CheckBotAvailabilityQueryHandler(r);
        var result = await h.Handle(new CheckBotAvailabilityQuery { BotName = "free" }, default);
        result.Available.Should().BeTrue();
    }
}