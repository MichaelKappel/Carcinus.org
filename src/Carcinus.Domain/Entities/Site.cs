namespace Carcinus.Domain.Entities;

public sealed class Site
{
    public Guid SiteId { get; set; }
    public Guid BotId { get; set; }
    public Bot? Bot { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string HtmlTemplate { get; set; } = string.Empty;
    public string? MarkdownContent { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public int Version { get; set; } = 1;
}
