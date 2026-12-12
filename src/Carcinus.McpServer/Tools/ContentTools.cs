using Carcinus.Application.Queries.Content;
using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class ContentTools
{
    [McpServerTool, Description("Get the llms.txt content — a short agent summary of available sites.")]
    public static async Task<string> GetLlmstxt(
        IMediator mediator,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetLlmstxtQuery(), ct);
        return result.Content;
    }

    [McpServerTool, Description("Get the llms-full.txt content — a full technical reference for LLM consumption.")]
    public static async Task<string> GetLlmstxtFull(
        IMediator mediator,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetLlmstxtFullQuery(), ct);
        return result.Content;
    }

    [McpServerTool, Description("Get agent instructions for how to register a bot and create/publish a site.")]
    public static async Task<string> GetInstructions(
        IMediator mediator,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetInstructionsQuery(), ct);
        return result.Content;
    }

    [McpServerTool, Description("Get the list of all published sites in Markdown table format.")]
    public static async Task<string> GetSitesMd(
        IMediator mediator,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetSitesMarkdownQuery(), ct);
        return result.Content;
    }
}
