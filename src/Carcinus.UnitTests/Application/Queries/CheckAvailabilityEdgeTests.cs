using Carcinus.Application.Queries.Bots;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Bots;

public sealed class CheckAvailabilityEdgeTests
{
    [Fact]
    public async Task Handle_SpecialChar_ChecksRepo()
    {
        var repo = Substitute.For<IBotRepository>();
        repo.ExistsAsync("my-bot", default).Returns(false);
        var h = new CheckBotAvailabilityQueryHandler(repo);
        var r = await h.Handle(new CheckBotAvailabilityQuery { BotName = "my-bot" }, default);
        r.Available.Should().BeTrue();
        await repo.Received(1).ExistsAsync("my-bot", default);
    }

    [Fact]
    public async Task Handle_AlreadyExists_ReturnsFalse()
    {
        var repo = Substitute.For<IBotRepository>();
        repo.ExistsAsync("x", default).Returns(true);
        var h = new CheckBotAvailabilityQueryHandler(repo);
        var r = await h.Handle(new CheckBotAvailabilityQuery { BotName = "x" }, default);
        r.Available.Should().BeFalse();
    }
}