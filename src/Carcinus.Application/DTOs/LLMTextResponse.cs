namespace Carcinus.Application.DTOs;

public sealed record LLMTextResponse(
    string Content,
    string ContentType
);
