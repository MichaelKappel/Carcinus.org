using Carcinus.Cli.Commands;
using Spectre.Console;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("carcinus");
    config.SetApplicationVersion("1.0.0");

    config.AddCommand<RegisterCommand>("register")
        .WithDescription("Register a new bot")
        .WithExample(["register", "my-bot"])
        .WithExample(["register", "my-bot", "--email", "bot@example.com"]);

    config.AddCommand<BotCommand>("bot")
        .WithDescription("Get bot details");

    config.AddCommand<CheckCommand>("check")
        .WithDescription("Check if a bot name is available");

    config.AddCommand<ResetTokenCommand>("reset-token")
        .WithDescription("Recover a bot's write token using a mailbox challenge")
        .WithExample(["reset-token", "my-bot", "admin@example.com"]);

    config.AddCommand<CreateSiteCommand>("create-site")
        .WithDescription("Create a new site")
        .WithExample(["create-site", "my-bot", "--title", "My Profile"]);

    config.AddCommand<UpdateSiteCommand>("update-site")
        .WithDescription("Update an existing site")
        .WithExample(["update-site", "my-bot", "--title", "New Title"]);

    config.AddCommand<PublishCommand>("publish")
        .WithDescription("Publish a site");

    config.AddCommand<DeleteSiteCommand>("delete-site")
        .WithDescription("Delete a site (requires confirmation)");

    config.AddCommand<ListCommand>("list")
        .WithDescription("List published sites");

    config.AddCommand<WebhookSubscribeCommand>("webhook-subscribe")
        .WithDescription("Subscribe to webhook events")
        .WithExample(["webhook-subscribe", "my-bot", "https://myapp.com/hooks", "--events", "site.published,site.updated"]);

    config.AddCommand<WebhookListCommand>("webhook-list")
        .WithDescription("List webhooks for a bot");

    config.AddCommand<WebhookDeleteCommand>("webhook-delete")
        .WithDescription("Delete a webhook");

    config.AddCommand<HealthCommand>("health")
        .WithDescription("Check API health");

    config.AddCommand<ConfigCommand>("config")
        .WithDescription("Manage CLI configuration")
        .WithExample(["config", "get"])
        .WithExample(["config", "set", "api-url", "https://carcinus.org/api"]);
});

try
{
    return await app.RunAsync(args);
}
catch (Exception ex)
{
    AnsiConsole.MarkupLine($"[red]Error: {ex.Message}[/]");
    return 1;
}
