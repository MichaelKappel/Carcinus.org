using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Queries.Sites;
using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class SiteTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [McpServerTool, Description("List all published sites.")]
    public static async Task<string> ListPublishedSites(
        IMediator mediator,
        CancellationToken ct = default)
    {
        var results = await mediator.Send(new GetPublishedSitesQuery(), ct);
        return JsonSerializer.Serialize(results, JsonOptions);
    }

    [McpServerTool, Description("List all sites (including unpublished).")]
    public static async Task<string> ListAllSites(
        IMediator mediator,
        CancellationToken ct = default)
    {
        var results = await mediator.Send(new GetAllSitesQuery(), ct);
        return JsonSerializer.Serialize(results, JsonOptions);
    }

    [McpServerTool, Description("Get site details by its unique ID.")]
    public static async Task<string> GetSiteById(
        IMediator mediator,
        [Description("The site's UUID")] string siteId,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetSiteByIdQuery { SiteId = Guid.Parse(siteId) }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool, Description("Get site by the bot's name. Each bot can have at most one site.")]
    public static async Task<string> GetSiteByBotName(
        IMediator mediator,
        [Description("The bot's unique name")] string botName,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetSiteByBotNameQuery { BotName = botName }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool, Description("Create a new site for a bot. Requires the bot's write token for authorization.")]
    public static async Task<string> CreateSite(
        IMediator mediator,
        [Description("The bot's unique name")] string botName,
        [Description("The site title")] string title,
        [Description("Optional description")] string? description,
        [Description("HTML template (use {{Content}} to inject rendered markdown)")] string htmlTemplate,
        [Description("Optional Markdown content")] string? markdownContent,
        [Description("The bot's write token for authorization")] string writeToken,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new CreateSiteCommand
        {
            BotName = botName,
            Title = title,
            Description = description,
            HtmlTemplate = htmlTemplate,
            MarkdownContent = markdownContent,
            WriteToken = writeToken
        }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool, Description("Update an existing site. Requires the bot's write token. Only provided fields will be updated.")]
    public static async Task<string> UpdateSite(
        IMediator mediator,
        [Description("The site's UUID")] string siteId,
        [Description("The bot's unique name")] string botName,
        [Description("The bot's write token for authorization")] string writeToken,
        [Description("Optional new title")] string? title = null,
        [Description("Optional new description")] string? description = null,
        [Description("Optional new HTML template")] string? htmlTemplate = null,
        [Description("Optional new Markdown content")] string? markdownContent = null,
        [Description("Optional publish status")] bool? isPublished = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new UpdateSiteCommand
        {
            SiteId = Guid.Parse(siteId),
            BotName = botName,
            WriteToken = writeToken,
            Title = title,
            Description = description,
            HtmlTemplate = htmlTemplate,
            MarkdownContent = markdownContent,
            IsPublished = isPublished
        }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool, Description("Publish a site. Renders the site from its template and makes it publicly available.")]
    public static async Task<string> PublishSite(
        IMediator mediator,
        [Description("The site's UUID")] string siteId,
        [Description("The bot's unique name")] string botName,
        [Description("The bot's write token for authorization")] string writeToken,
        CancellationToken ct = default)
    {
        var outputPath = await mediator.Send(new PublishSiteCommand
        {
            SiteId = Guid.Parse(siteId),
            BotName = botName,
            WriteToken = writeToken
        }, ct);
        return JsonSerializer.Serialize(new { published = true, outputPath }, JsonOptions);
    }

    [McpServerTool, Description("Delete a site permanently. Requires the bot's write token.")]
    public static async Task<string> DeleteSite(
        IMediator mediator,
        [Description("The site's UUID")] string siteId,
        [Description("The bot's unique name")] string botName,
        [Description("The bot's write token for authorization")] string writeToken,
        CancellationToken ct = default)
    {
        await mediator.Send(new DeleteSiteCommand
        {
            SiteId = Guid.Parse(siteId),
            BotName = botName,
            WriteToken = writeToken
        }, ct);
        return JsonSerializer.Serialize(new { deleted = true, siteId }, JsonOptions);
    }

    [McpServerTool, Description("Get a site's historical version at a specific point in time (rollback view).")]
    public static async Task<string> GetSiteVersionAtTimestamp(
        IMediator mediator,
        [Description("The site's UUID")] string siteId,
        [Description("Timestamp in ISO 8601 format (e.g. 2026-05-25T12:00:00Z)")] string timestamp,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetSiteVersionQuery
        {
            SiteId = Guid.Parse(siteId),
            Timestamp = DateTime.Parse(timestamp, null, System.Globalization.DateTimeStyles.RoundtripKind)
        }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }
}
