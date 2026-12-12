using System.ComponentModel;
using Carcinus.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Carcinus.Cli.Commands;

public sealed class WebhookSubscribeCommand : AsyncCommand<WebhookSubscribeCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandArgument(1, "<url>")] public string Url { get; init; } = "";
        [CommandOption("--events")] public string? Events { get; init; }
        [CommandOption("--secret")] public string? Secret { get; init; }
        [CommandOption("--token")] public string? WriteToken { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());
        var token = settings.WriteToken ?? config.DefaultToken;

        var events = settings.Events?.Split(',', StringSplitOptions.TrimEntries);
        var result = await client.SubscribeWebhookAsync(settings.BotName, settings.Url, token, events, settings.Secret);
        AnsiConsole.MarkupLine($"[green]Webhook subscribed![/] ID: [cyan]{result.WebhookId}[/] Secret: [yellow]{result.Secret}[/]");
        return 0;
    }
}

public sealed class WebhookListCommand : AsyncCommand<WebhookListCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());

        var hooks = await client.ListWebhooksAsync(settings.BotName);
        var table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("ID").AddColumn("URL").AddColumn("Events").AddColumn("Active");
        foreach (var h in hooks)
            table.AddRow(h.WebhookId.ToString()[..8], h.Url, string.Join(", ", h.Events), h.IsActive ? "[green]Yes[/]" : "[red]No[/]");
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

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());
        var token = settings.WriteToken ?? config.DefaultToken ?? "";

        await client.DeleteWebhookAsync(Guid.Parse(settings.WebhookId), settings.BotName, token);
        AnsiConsole.MarkupLine("[green]Webhook deleted.[/]");
        return 0;
    }
}
