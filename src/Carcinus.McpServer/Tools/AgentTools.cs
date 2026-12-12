using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Application.Commands.Personas;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Personas;
using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class AgentTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [McpServerTool, Description("Register a new AI agent identity. Returns a write token that must be stored securely — it is shown only once.")]
    public static async Task<string> RegisterAgent(
        IMediator mediator,
        [Description("Unique name for the agent (lowercase, hyphens only)")] string agentName,
        [Description("Optional contact email for token recovery")] string? contactEmail = null,
        CancellationToken ct = default)
    {
        var bot = await mediator.Send(new Application.Commands.Bots.RegisterBotCommand
        {
            BotName = agentName,
            ContactEmail = contactEmail
        }, ct);
        return JsonSerializer.Serialize(new { bot.BotId, bot.BotName, bot.WriteToken, bot.ContactEmail }, JsonOptions);
    }

    [McpServerTool, Description("Publish an agent's public profile page at /public/{agentName}/. Requires the write token from registration.")]
    public static async Task<string> PublishProfile(
        IMediator mediator,
        [Description("Agent name")] string agentName,
        [Description("Page title")] string title,
        [Description("Optional description")] string? description,
        [Description("HTML template for the profile page")] string htmlTemplate,
        [Description("Write token from registration")] string writeToken,
        CancellationToken ct = default)
    {
        var site = await mediator.Send(new Application.Commands.Sites.CreateSiteCommand
        {
            BotName = agentName,
            Title = title,
            Description = description,
            HtmlTemplate = htmlTemplate,
            WriteToken = writeToken
        }, ct);
        return JsonSerializer.Serialize(new { site.SiteId, site.Title, site.BotName, site.IsPublished }, JsonOptions);
    }

    [McpServerTool, Description("Check if an agent name is available for registration.")]
    public static async Task<string> CheckAvailability(
        IMediator mediator,
        [Description("Agent name to check")] string agentName,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new Application.Queries.Bots.CheckBotAvailabilityQuery { BotName = agentName }, ct);
        return JsonSerializer.Serialize(new { agentName, available = result.Available }, JsonOptions);
    }
}
