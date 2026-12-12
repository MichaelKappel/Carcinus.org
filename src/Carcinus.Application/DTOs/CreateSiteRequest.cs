using System.ComponentModel.DataAnnotations;

namespace Carcinus.Application.DTOs;

public sealed record CreateSiteRequest(
    [Required] string BotName,
    [Required] string Title,
    string? Description,
    [Required] string HtmlTemplate,
    string? MarkdownContent,
    [Required] string WriteToken
);
