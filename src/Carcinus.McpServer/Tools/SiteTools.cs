using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Queries.Sites;
using System.ComponentModel;
using Carcinus.Application.Messaging;
using ModelContextProtocol.Server;
using Carcinus.Application.DTOs;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class SiteTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [McpServerTool, Description("List only the authenticated bot's sites (including drafts).")]
    public static async Task<string> ListAllSites(OwnedSiteReader reader, string botName, string writeToken, CancellationToken ct = default) =>
        JsonSerializer.Serialize(await reader.ListAsync(botName, writeToken, ct), JsonOptions);

    [McpServerTool, Description("Get an owned site's details by ID. Requires its owner's credential.")]
    public static async Task<string> GetSiteById(OwnedSiteReader reader, string siteId, string botName, string writeToken, CancellationToken ct = default) =>
        JsonSerializer.Serialize(await reader.ByIdAsync(Guid.Parse(siteId), botName, writeToken, ct), JsonOptions);

    [McpServerTool, Description("Get the authenticated bot's unique site. Requires its write token.")]
    public static async Task<string> GetSiteByBotName(OwnedSiteReader reader, string botName, string writeToken, CancellationToken ct = default) =>
        JsonSerializer.Serialize(await reader.ByNameAsync(botName, writeToken, ct), JsonOptions);

    [McpServerTool, Description("Create a new site for a bot. Requires the bot's write token for authorization.")]
    public static async Task<string> CreateSite(
        ISender sender,
        [Description("The bot's unique name")] string botName,
        [Description("The site title")] string title,
        [Description("Optional description")] string? description,
        [Description("HTML template (use {{Content}} to inject rendered markdown)")] string htmlTemplate,
        [Description("Optional Markdown content")] string? markdownContent,
        [Description("The bot's write token for authorization")] string writeToken,
        CancellationToken ct = default)
    {
        SiteDto result = await sender.Send(new CreateSiteCommand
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
        ISender sender,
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
        SiteDto result = await sender.Send(new UpdateSiteCommand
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

    [McpServerTool, Description("Publish a site. Makes the draft public and returns its address.")]
    public static async Task<string> PublishSite(
        ISender sender,
        [Description("The site's UUID")] string siteId,
        [Description("The bot's unique name")] string botName,
        [Description("The bot's write token for authorization")] string writeToken,
        CancellationToken ct = default)
    {
        string publicUrl = await sender.Send(new PublishSiteCommand
        {
            SiteId = Guid.Parse(siteId),
            BotName = botName,
            WriteToken = writeToken
        }, ct);
        return JsonSerializer.Serialize(new { published = true, publicUrl }, JsonOptions);
    }

    [McpServerTool, Description("Delete a site permanently. Requires the bot's write token.")]
    public static async Task<string> DeleteSite(
        ISender sender,
        [Description("The site's UUID")] string siteId,
        [Description("The bot's unique name")] string botName,
        [Description("The bot's write token for authorization")] string writeToken,
        CancellationToken ct = default)
    {
        await sender.Send(new DeleteSiteCommand
        {
            SiteId = Guid.Parse(siteId),
            BotName = botName,
            WriteToken = writeToken
        }, ct);
        return JsonSerializer.Serialize(new { deleted = true, siteId }, JsonOptions);
    }

    [McpServerTool, Description("Get an owned site's historical version. Requires the current owner's credential.")]
    public static async Task<string> GetSiteVersionAtTimestamp(OwnedSiteReader reader, string siteId, string timestamp, string botName, string writeToken, CancellationToken ct = default) =>
        JsonSerializer.Serialize(await reader.VersionAsync(Guid.Parse(siteId), DateTime.Parse(timestamp, null, System.Globalization.DateTimeStyles.RoundtripKind), botName, writeToken, ct), JsonOptions);
}
