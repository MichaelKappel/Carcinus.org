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

builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<BotTools>()
    .WithTools<SiteTools>()
    .WithTools<PublicReadTools>()
    .WithTools<ContentTools>()
    .WithTools<MeetingTools>()
    .WithTools<DirectedCollaborationTools>()
    .WithTools<GovernedEvidenceTools>();

builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

await builder.Build().RunAsync();
