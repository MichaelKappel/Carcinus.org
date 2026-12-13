using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Bots;

public sealed class GetBotByBotNameHandlerTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();

    private GetBotByBotNameQueryHandler CreateSut()
        => new(_botRepo);

    [Fact]
    public async Task Handle_WhenBotExists_ShouldReturnBotDto()
    {
        var botId = Guid.NewGuid();
        var createdUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var updatedUtc = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var bot = new Bot
        {
            BotId = botId,
            BotName = "test-bot",
            ContactEmail = "test@example.com",
            CreatedUtc = createdUtc,
            UpdatedUtc = updatedUtc
        };
        var query = new GetBotByBotNameQuery { BotName = "test-bot" };
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);

        var sut = CreateSut();
        var result = await sut.Handle(query, CancellationToken.None);

        result.Should().NotBeNull();
        result.BotId.Should().Be(botId);
        result.BotName.Should().Be("test-bot");
        System.Text.Json.JsonSerializer.Serialize(result).Should().NotContain("test@example.com").And.NotContain("ContactEmail");
        result.CreatedUtc.Should().Be(createdUtc);
        result.UpdatedUtc.Should().Be(updatedUtc);
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ShouldThrowKeyNotFoundException()
    {
        var query = new GetBotByBotNameQuery { BotName = "nonexistent-bot" };
        _botRepo.GetByBotNameAsync("nonexistent-bot", Arg.Any<CancellationToken>())
            .Returns((Bot?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
    }
}
