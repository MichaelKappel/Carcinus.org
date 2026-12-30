using System.ComponentModel;
using Carcinus.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Carcinus.Cli.Commands;

public sealed class WebhookListCommand : AsyncCommand<WebhookListCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandOption("--offset")] public int Offset { get; init; } = 0;
        [CommandOption("--limit")] public int Limit { get; init; } = 20;
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());

        string token = config.DefaultToken ?? "";
        List<WebhookResponse> hooks = await client.ListWebhooksAsync(settings.BotName, token, settings.Offset, settings.Limit, cancellationToken: cancellationToken);
        Table table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("ID").AddColumn("Events").AddColumn("Delivery");
        foreach (WebhookResponse h in hooks)
            table.AddRow(h.WebhookId.ToString(), Markup.Escape(string.Join(", ", h.Events)), "Blocked");
        AnsiConsole.Write(table);
        return 0;
    }
}

public sealed class WebhookDeleteCommand : AsyncCommand<WebhookDeleteCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandArgument(1, "<webhook-id>")] public string WebhookId { get; init; } = "";
        [CommandOption("--token")] public string? WriteToken { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());
        string token = settings.WriteToken ?? config.DefaultToken ?? "";

        await client.DeleteWebhookAsync(Guid.Parse(settings.WebhookId), settings.BotName, token, cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine("[green]Webhook deleted.[/]");
        return 0;
    }
}
