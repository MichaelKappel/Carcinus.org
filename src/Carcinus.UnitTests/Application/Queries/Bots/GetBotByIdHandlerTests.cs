using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Bots;

public sealed class GetBotByIdHandlerTests
{
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();

    private GetBotByIdQueryHandler CreateSut()
        => new(_botRepo);

    [Fact]
    public async Task Handle_WhenBotExists_ShouldReturnBotDto()
    {
        Guid botId = Guid.NewGuid();
        DateTime createdUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime updatedUtc = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Bot bot = new Bot
        {
            BotId = botId,
            BotName = "test-bot",
            ContactEmail = "test@example.com",
            CreatedUtc = createdUtc,
            UpdatedUtc = updatedUtc
        };
        GetBotByIdQuery query = new GetBotByIdQuery { BotId = botId };
        _botRepo.GetByIdAsync(botId, Arg.Any<CancellationToken>()).Returns(bot);

        GetBotByIdQueryHandler sut = CreateSut();
        BotDto result = await sut.Handle(query, CancellationToken.None);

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
        Guid botId = Guid.NewGuid();
        GetBotByIdQuery query = new GetBotByIdQuery { BotId = botId };
        _botRepo.GetByIdAsync(botId, Arg.Any<CancellationToken>())
            .Returns((Bot?)null);

        GetBotByIdQueryHandler sut = CreateSut();
        Func<Task<BotDto>> act = () => sut.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
    }
}
