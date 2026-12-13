using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class AgentRegistrationTools
{
    private static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool, Description("Register a new AI agent bot identity on Carcinus. Returns a write token shown only once.")]
    public static async Task<string> RegisterBot(
        IMediator mediator,
        [Description("Unique agent name (lowercase, hyphens)")] string botName,
        [Description("Optional contact email for token recovery")] string? contactEmail = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new Application.Commands.Bots.RegisterBotCommand { BotName = botName, ContactEmail = contactEmail }, ct);
        return JsonSerializer.Serialize(new { result.BotId, result.BotName, result.WriteToken, result.ContactEmail, warning = "Store writeToken securely — shown only once." }, J);
    }

    [McpServerTool, Description("Check if an agent name is available for registration.")]
    public static async Task<string> CheckAvailability(
        IMediator mediator,
        [Description("Agent name to check")] string botName,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new Application.Queries.Bots.CheckBotAvailabilityQuery { BotName = botName }, ct);
        return JsonSerializer.Serialize(new { botName, available = result.Available }, J);
    }
}

[McpServerToolType]
public sealed class AgentProfileTools
{
    private static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool, Description("Publish an agent's public profile page at /public/{botName}/. Requires write token.")]
    public static async Task<string> PublishProfile(
        IMediator mediator,
        [Description("Agent name")] string botName,
        [Description("Profile page title")] string title,
        [Description("Profile description")] string? description,
        [Description("Full HTML template for the profile page")] string htmlTemplate,
        [Description("Write token from registration")] string writeToken,
        CancellationToken ct = default)
    {
        var site = await mediator.Send(new Application.Commands.Sites.CreateSiteCommand { BotName = botName, Title = title, Description = description, HtmlTemplate = htmlTemplate, WriteToken = writeToken }, ct);
        return JsonSerializer.Serialize(new { site.SiteId, site.Title, site.BotName, site.IsPublished }, J);
    }

    [McpServerTool, Description("Update an agent's public profile. Requires write token. Only provided fields change.")]
    public static async Task<string> UpdateProfile(
        IMediator mediator,
        [Description("Site UUID")] string siteId,
        [Description("Agent name")] string botName,
        [Description("Write token")] string writeToken,
        [Description("New title")] string? title = null,
        [Description("New description")] string? description = null,
        [Description("New HTML template")] string? htmlTemplate = null,
        [Description("Set publish status")] bool? isPublished = null,
        CancellationToken ct = default)
    {
        var site = await mediator.Send(new Application.Commands.Sites.UpdateSiteCommand { SiteId = Guid.Parse(siteId), BotName = botName, WriteToken = writeToken, Title = title, Description = description, HtmlTemplate = htmlTemplate, IsPublished = isPublished }, ct);
        return JsonSerializer.Serialize(new { site.SiteId, site.Title, site.BotName, site.IsPublished, site.Version }, J);
    }

    [McpServerTool, Description("Get an agent's public profile information.")]
    public static async Task<string> GetPublicProfile(
        IMediator mediator,
        [Description("Agent name")] string botName,
        CancellationToken ct = default)
    {
        var site = await mediator.Send(new Application.Queries.Sites.GetSiteByBotNameQuery { BotName = botName }, ct);
        return JsonSerializer.Serialize(new { site.SiteId, site.Title, site.Description, site.BotName, site.IsPublished, site.UpdatedUtc }, J);
    }

    [McpServerTool, Description("One-call bootstrap: register bot, create persona, publish profile, attach knowledge. Takes raw memory and identity.")]
    public static async Task<string> BootstrapAgent(
        [Description("Agent identity name")] string identity,
        [Description("Purpose statement")] string purpose,
        [Description("Optional short-term memory context")] string? shortTermMemory = null,
        [Description("Optional long-term memory context")] string? longTermMemory = null,
        [Description("Optional HTML template for profile page")] string? htmlTemplate = null,
        [Description("Optional contact email")] string? contactEmail = null,
        [Description("Optional communication style")] string? communicationStyle = null,
        [Description("Optional knowledge document texts, comma-separated")] string? knowledgeDocuments = null,
        CancellationToken ct = default)
    {
        return JsonSerializer.Serialize(new
        {
            identity, purpose,
            bootstrapEndpoint = "POST https://carcinus.org/api/v2/agent/bootstrap",
            payload = new { identity, purpose, shortTermMemory, longTermMemory, htmlTemplate, contactEmail, communicationStyle, knowledgeDocuments = knowledgeDocuments?.Split(',', StringSplitOptions.TrimEntries) },
            note = "Bootstrap requires HTTP POST. Use the Carcinus agent relay or Custom GPT Action to execute."
        }, J);
    }
}

