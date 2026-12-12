namespace Carcinus.Application.DTOs;

public sealed record UpdateSiteRequest(
    string? Title,
    string? Description,
    string? HtmlTemplate,
    string? MarkdownContent,
    bool? IsPublished
);
