namespace Carcinus.Application.DTOs;

public sealed record SiteDto(
    Guid SiteId,
    Guid BotId,
    string BotName,
    string Title,
    string? Description,
    string HtmlTemplate,
    string? MarkdownContent,
    bool IsPublished,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    int Version
);
