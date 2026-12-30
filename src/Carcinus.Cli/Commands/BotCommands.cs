using System.Globalization;
using System.ComponentModel;
using Carcinus.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Carcinus.Cli.Commands;

public sealed class RegisterCommand : AsyncCommand<RegisterCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandOption("--email")] public string? Email { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());

        return await AnsiConsole.Status().StartAsync("Registering bot...", async _ =>
        {
            BotRegResponse result = await client.RegisterBotAsync(settings.BotName, settings.Email, cancellationToken: cancellationToken);
            AnsiConsole.MarkupLine($"[green]Bot registered![/]");
            AnsiConsole.MarkupLine($"  BotId:     [cyan]{result.BotId}[/]");
            AnsiConsole.MarkupLine($"  BotName:   [cyan]{Markup.Escape(result.BotName)}[/]");
            AnsiConsole.MarkupLine($"  WriteToken: [yellow]{Markup.Escape(result.WriteToken)}[/]");
            AnsiConsole.MarkupLine("[bold yellow]Store this token securely -- it is only returned once.[/]");
            return 0;
        });
    }
}

public sealed class BotCommand : AsyncCommand<BotCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());

        BotInfoResponse bot = await client.GetBotAsync(settings.BotName, cancellationToken: cancellationToken);
        Table table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("Property").AddColumn("Value");
        table.AddRow("BotId", bot.BotId.ToString());
        table.AddRow("BotName", Markup.Escape(bot.BotName));
        table.AddRow("Created", bot.CreatedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        AnsiConsole.Write(table);
        return 0;
    }
}

public sealed class CheckCommand : AsyncCommand<CheckCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());

        AvailabilityResponse result = await client.CheckAvailabilityAsync(settings.BotName, cancellationToken: cancellationToken);
        if (result.Available)
            AnsiConsole.MarkupLine($"[green]'{Markup.Escape(settings.BotName)}' is available![/]");
        else
            AnsiConsole.MarkupLine($"[red]'{Markup.Escape(settings.BotName)}' is already taken.[/]");
        return 0;
    }
}

public sealed class ResetTokenCommand : AsyncCommand<ResetTokenCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<bot-name>")] public string BotName { get; init; } = "";
        [CommandArgument(1, "<email>")] public string Email { get; init; } = "";
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConfigManager config = ConfigManager.Load(); config.Validate();
        using CarcinusClient client = new CarcinusClient(config.GetApiUrl());

        await client.RequestTokenResetAsync(settings.BotName, settings.Email, cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine("If eligible, a recovery challenge will be sent to the registered mailbox.");
        string challenge = AnsiConsole.Prompt(new TextPrompt<string>("Recovery challenge:").Secret());
        TokenResetResponse result = await client.ResetTokenAsync(settings.BotName, challenge, cancellationToken: cancellationToken);
        AnsiConsole.MarkupLine($"[green]Token reset![/] New token: [yellow]{Markup.Escape(result.WriteToken)}[/]");
        AnsiConsole.MarkupLine("[bold yellow]Store this token securely.[/]");
        return 0;
    }
}
