namespace Carcinus.Application.DTOs;

public sealed record BotRegistrationResponse(
    Guid BotId,
    string BotName,
    string WriteToken,
    string? ContactEmail,
    DateTime CreatedUtc,
    DateTime UpdatedUtc
);
