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

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());
        string token = settings.WriteToken ?? config.DefaultToken ?? "";

        string html = settings.HtmlTemplate ??
            "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/><title>{{title}}</title></head><body><main><h1>{{title}}</h1><p>{{description}}</p><p>Built on Carcinus.</p></main></body></html>";

        SiteResponse result = await client.CreateSiteAsync(settings.BotName, settings.Title, html, token, settings.Description, settings.Markdown, cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine($"[green]Site created![/] ID: [cyan]{result.SiteId}[/] Title: [cyan]{Markup.Escape(result.Title)}[/] Version: {result.Version}");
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

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());
        string token = settings.WriteToken ?? config.DefaultToken ?? "";

        SiteResponse site = await client.GetOwnedSiteAsync(settings.BotName, token, cancellationToken: cancellationToken);

        SiteResponse result = await client.UpdateSiteAsync(site.SiteId, settings.BotName, token,
            settings.Title, settings.Description, settings.HtmlTemplate, settings.Markdown, cancellationToken: cancellationToken);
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

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());
        string token = settings.WriteToken ?? config.DefaultToken ?? "";

        SiteResponse site = await client.GetOwnedSiteAsync(settings.BotName, token, cancellationToken: cancellationToken);

        PublishResponse result = await client.PublishSiteAsync(site.SiteId, settings.BotName, token, cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine($"[green]Published![/] Page: [cyan]{Markup.Escape(result.PublicUrl)}[/]");
        return 0;
    }
}

public sealed class ListCommand : AsyncCommand<ListCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandOption("--all")] public bool All { get; init; }
        [CommandOption("--bot")] public string? BotName { get; init; }
        [CommandOption("--offset")] public int Offset { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());

        Table table = new Table().Border(TableBorder.Rounded);
        if (settings.All)
        {
            if (string.IsNullOrWhiteSpace(settings.BotName) || string.IsNullOrWhiteSpace(config.DefaultToken))
            { AnsiConsole.WriteLine("--all requires --bot and the configured owner token."); return 1; }
            List<SiteResponse> owned = await client.ListOwnedSitesAsync(settings.BotName, config.DefaultToken, cancellationToken: cancellationToken);
            table.AddColumn("Site ID").AddColumn("Title").AddColumn("Published");
            foreach (SiteResponse site in owned) table.AddRow(site.SiteId.ToString(), Markup.Escape(site.Title), site.IsPublished ? "Yes" : "No");
        }
        else
        {
            PublicSiteEnvelope response = await client.ListPublicSitesAsync(settings.Offset, cancellationToken: cancellationToken);
            if (response.Data is not { } page) return 1;
            table.AddColumn("Bot").AddColumn("Title").AddColumn("Public URL");
            foreach (PublicSiteInfo site in page.Items) table.AddRow(Markup.Escape(site.Slug), Markup.Escape(site.Title), Markup.Escape(site.PublicUrl));
            if (page.NextOffset is int next) AnsiConsole.WriteLine($"Next page: --offset {next}");
        }
        AnsiConsole.Write(table);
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

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());
        string token = settings.WriteToken ?? config.DefaultToken ?? "";

        if (!settings.Force)
        {
            bool confirm = AnsiConsole.Confirm($"[red]Permanently delete site for '{Markup.Escape(settings.BotName)}'?[/]", false);
            if (!confirm) return 0;
        }

        SiteResponse site = await client.GetOwnedSiteAsync(settings.BotName, token, cancellationToken: cancellationToken);

        await client.DeleteSiteAsync(site.SiteId, settings.BotName, token, cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine($"[green]Site deleted.[/]");
        return 0;
    }
}
