using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Queries.Bots;
using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class BotTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [McpServerTool, Description("Register a new bot with a unique name. Returns bot details including a write token that must be stored securely (it is only returned once).")]
    public static async Task<string> RegisterBot(
        IMediator mediator,
        [Description("Unique name for the bot (letters, digits, hyphens, underscores)")] string botName,
        [Description("Optional contact email address")] string? contactEmail = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new RegisterBotCommand
        {
            BotName = botName,
            ContactEmail = contactEmail
        }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool, Description("Get bot details by its unique ID.")]
    public static async Task<string> GetBotById(
        IMediator mediator,
        [Description("The bot's UUID")] string botId,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetBotByIdQuery { BotId = Guid.Parse(botId) }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool, Description("Get bot details by its name.")]
    public static async Task<string> GetBotByName(
        IMediator mediator,
        [Description("The bot's unique name")] string botName,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetBotByBotNameQuery { BotName = botName }, ct);
        return JsonSerializer.Serialize(result, JsonOptions);
    }
}
