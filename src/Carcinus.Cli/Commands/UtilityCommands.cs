using System.ComponentModel;
using Carcinus.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Carcinus.Cli.Commands;

public sealed class HealthCommand : AsyncCommand<HealthCommand.Settings>
{
    public sealed class Settings : CommandSettings { }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());

        HealthResponse health = await client.HealthAsync(cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine($"[green]API Status:[/] {Markup.Escape(health.Status)}");
        foreach ((string name, string status) in health.Checks ?? new())
            AnsiConsole.MarkupLine($"  {Markup.Escape(name)}: {(status == "Healthy" ? "[green]" : "[red]")}{Markup.Escape(status)}[/]");
        return 0;
    }
}

public sealed class ConfigCommand : AsyncCommand<ConfigCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<get|set|unset>")] public string Action { get; init; } = "get";
        [CommandArgument(1, "[key]")] public string? Key { get; init; }
        [CommandArgument(2, "[value]")] public string? Value { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load();

        switch (settings.Action.ToLowerInvariant())
        {
            case "get":
                if (settings.Key is null)
                {
                    AnsiConsole.MarkupLine($"[cyan]api-url:[/] {Markup.Escape(config.GetDisplayValue("api-url"))}");
                    AnsiConsole.MarkupLine($"[cyan]token:  [/] {(config.DefaultToken is not null ? "****" : "not set")}");
                }
                else
                {
                    AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(settings.Key)}:[/] {Markup.Escape(config.GetDisplayValue(settings.Key))}");
                }
                break;
            case "set":
                if (settings.Key is null || settings.Value is null)
                { AnsiConsole.MarkupLine("[red]Usage: carcinus config set <key> <value>[/]"); return 1; }
                config.Set(settings.Key, settings.Value);
                AnsiConsole.MarkupLine($"[green]Set {Markup.Escape(settings.Key)}.[/]");
                break;
            case "unset":
                if (settings.Key is null)
                { AnsiConsole.MarkupLine("[red]Usage: carcinus config unset <key>[/]"); return 1; }
                config.Unset(settings.Key);
                AnsiConsole.MarkupLine($"[green]Unset {Markup.Escape(settings.Key)}.[/]");
                break;
            default:
                AnsiConsole.MarkupLine("[red]Usage: carcinus config <get|set|unset> [key] [value][/]");
                return 1;
        }
        return 0;
    }
}
