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
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());

        var health = await client.HealthAsync(cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine($"[green]API Status:[/] {health.Status}");
        foreach (var (name, status) in health.Checks ?? new())
            AnsiConsole.MarkupLine($"  {name}: {(status == "Healthy" ? "[green]" : "[red]")}{status}[/]");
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
        var config = ConfigManager.Load();

        switch (settings.Action.ToLower())
        {
            case "get":
                if (settings.Key is null)
                {
                    AnsiConsole.MarkupLine($"[cyan]api-url:[/] {config.ApiUrl ?? "not set"}");
                    AnsiConsole.MarkupLine($"[cyan]token:  [/] {(config.DefaultToken is not null ? "****" : "not set")}");
                }
                else
                {
                    var val = config.Get(settings.Key);
                    var display = settings.Key == "token" && val is not null ? "****" : val ?? "not set";
                    AnsiConsole.MarkupLine($"[cyan]{settings.Key}:[/] {display}");
                }
                break;
            case "set":
                if (settings.Key is null || settings.Value is null)
                { AnsiConsole.MarkupLine("[red]Usage: carcinus config set <key> <value>[/]"); return 1; }
                config.Set(settings.Key, settings.Value);
                AnsiConsole.MarkupLine($"[green]Set {settings.Key}.[/]");
                break;
            case "unset":
                if (settings.Key is null)
                { AnsiConsole.MarkupLine("[red]Usage: carcinus config unset <key>[/]"); return 1; }
                config.Unset(settings.Key);
                AnsiConsole.MarkupLine($"[green]Unset {settings.Key}.[/]");
                break;
            default:
                AnsiConsole.MarkupLine("[red]Usage: carcinus config <get|set|unset> [key] [value][/]");
                return 1;
        }
        return 0;
    }
}
