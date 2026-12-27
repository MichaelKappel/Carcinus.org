using Carcinus.Application;
using Carcinus.Infrastructure;
using Carcinus.McpServer.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPersonaServices(builder.Configuration, initializeTables: false);

// Only what the public server at /mcp leaves out on purpose: whole custom sites and private evidence. They run beside the database.
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<SiteTools>()
    .WithTools<GovernedEvidenceTools>();

builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

await builder.Build().RunAsync();
