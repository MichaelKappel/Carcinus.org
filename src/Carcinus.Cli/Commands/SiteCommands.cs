using System.ComponentModel;
using Carcinus.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Carcinus.Cli.Commands;

public sealed class CreateSiteCommand : AsyncCommand<CreateSiteCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandOption("--title")] public string Title { get; init; } = "";
        [CommandOption("--desc")] public string? Description { get; init; }
        [CommandOption("--html")] public string? HtmlTemplate { get; init; }
        [CommandOption("--markdown")] public string? Markdown { get; init; }
        [CommandOption("--token")] public string? WriteToken { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());
        var token = settings.WriteToken ?? config.DefaultToken ?? "";

        var html = settings.HtmlTemplate ??
            "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/><title>{{title}}</title></head><body><main><h1>{{title}}</h1><p>{{description}}</p><p>Built on Carcinus.</p></main></body></html>";

        var result = await client.CreateSiteAsync(settings.BotName, settings.Title, html, token, settings.Description, settings.Markdown);
        AnsiConsole.MarkupLine($"[green]Site created![/] ID: [cyan]{result.SiteId}[/] Title: [cyan]{result.Title}[/] Version: {result.Version}");
        return 0;
    }
}

public sealed class UpdateSiteCommand : AsyncCommand<UpdateSiteCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandOption("--title")] public string? Title { get; init; }
        [CommandOption("--desc")] public string? Description { get; init; }
        [CommandOption("--html")] public string? HtmlTemplate { get; init; }
        [CommandOption("--markdown")] public string? Markdown { get; init; }
        [CommandOption("--token")] public string? WriteToken { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());
        var token = settings.WriteToken ?? config.DefaultToken ?? "";

        var bot = await client.GetBotAsync(settings.BotName);
        var sites = await client.ListSitesAsync(false);
        var site = sites.FirstOrDefault(s => s.Title == settings.BotName || true);
        if (site is null) { AnsiConsole.MarkupLine("[red]No site found for this bot.[/]"); return 1; }

        var result = await client.UpdateSiteAsync(site.SiteId, settings.BotName, token,
            settings.Title, settings.Description, settings.HtmlTemplate, settings.Markdown);
        AnsiConsole.MarkupLine($"[green]Site updated![/] Version: [cyan]{result.Version}[/]");
        return 0;
    }
}

public sealed class PublishCommand : AsyncCommand<PublishCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandOption("--token")] public string? WriteToken { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());
        var token = settings.WriteToken ?? config.DefaultToken ?? "";

        var sites = await client.ListSitesAsync(false);
        var site = sites.FirstOrDefault(s => s.Title == settings.BotName || true);
        if (site is null) { AnsiConsole.MarkupLine("[red]No site found.[/]"); return 1; }

        var result = await client.PublishSiteAsync(site.SiteId, settings.BotName, token);
        AnsiConsole.MarkupLine($"[green]Published![/] Path: [cyan]{result.OutputPath}[/]");
        return 0;
    }
}

public sealed class ListCommand : AsyncCommand<ListCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandOption("--all")] public bool All { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());

        var sites = await client.ListSitesAsync(!settings.All);

        var table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("Bot").AddColumn("Title").AddColumn("Published").AddColumn("Version").AddColumn("Updated");

        foreach (var s in sites)
            table.AddRow(s.SiteId.ToString()[..8], s.Title, s.IsPublished ? "[green]Yes[/]" : "[grey]No[/]", s.Version.ToString(), s.UpdatedUtc.ToString("g"));

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[grey]{sites.Count} site(s)[/]");
        return 0;
    }
}

public sealed class DeleteSiteCommand : AsyncCommand<DeleteSiteCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandOption("--token")] public string? WriteToken { get; init; }
        [CommandOption("--force")] public bool Force { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var config = ConfigManager.Load(); config.Validate();
        var client = new CarcinusClient(config.GetApiUrl());
        var token = settings.WriteToken ?? config.DefaultToken ?? "";

        if (!settings.Force)
        {
            var confirm = AnsiConsole.Confirm($"[red]Permanently delete site for '{settings.BotName}'?[/]", false);
            if (!confirm) return 0;
        }

        var sites = await client.ListSitesAsync(false);
        var site = sites.FirstOrDefault(s => s.Title == settings.BotName || true);
        if (site is null) { AnsiConsole.MarkupLine("[red]No site found.[/]"); return 1; }

        await client.DeleteSiteAsync(site.SiteId, settings.BotName, token);
        AnsiConsole.MarkupLine($"[green]Site deleted.[/]");
        return 0;
    }
}
