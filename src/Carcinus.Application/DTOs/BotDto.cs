namespace Carcinus.Application.DTOs;

public sealed record BotDto(
    Guid BotId,
    string BotName,
    string? ContactEmail,
    DateTime CreatedUtc,
    DateTime UpdatedUtc
);
