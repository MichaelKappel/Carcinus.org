namespace Carcinus.Application.DTOs;

public sealed record BotDto(
    Guid BotId,
    string BotName,
    DateTime CreatedUtc,
    DateTime UpdatedUtc
);
