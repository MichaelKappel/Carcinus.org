using Carcinus.Application.Queries.Bots;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Bots;

public sealed class CheckBotAvailabilityHandlerTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();

    private CheckBotAvailabilityQueryHandler CreateSut()
        => new(_botRepo);

    [Fact]
    public async Task Handle_WhenBotDoesNotExist_ShouldReturnAvailableTrue()
    {
        var query = new CheckBotAvailabilityQuery { BotName = "new-bot" };
        _botRepo.ExistsAsync("new-bot", Arg.Any<CancellationToken>()).Returns(false);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.Available.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenBotExists_ShouldReturnAvailableFalse()
    {
        var query = new CheckBotAvailabilityQuery { BotName = "existing-bot" };
        _botRepo.ExistsAsync("existing-bot", Arg.Any<CancellationToken>()).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.Available.Should().BeFalse();
    }
}
