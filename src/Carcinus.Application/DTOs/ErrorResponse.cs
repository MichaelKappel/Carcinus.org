namespace Carcinus.Application.DTOs;

public sealed record ErrorResponse(
    string ErrorCode,
    string Title,
    string Detail,
    int StatusCode,
    string? RecoveryInstructions = null,
    Dictionary<string, string[]>? ValidationErrors = null
);
