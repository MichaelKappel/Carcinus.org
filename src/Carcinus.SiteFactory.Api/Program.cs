using System.Globalization;
using Carcinus.Application;
using Carcinus.Application.PublicRead;
using Carcinus.Endpoints;
using Carcinus.Endpoints.Filters;
using Carcinus.Infrastructure;
using Carcinus.Infrastructure.Persistence;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;

// The API without the pages of the site. It has no addresses of its own: all of them live in Carcinus.Endpoints, which the site serves too.
// Live rooms, the network and MCP are kept in the memory of the site's process, so this host does not offer them.
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, log) => log
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Fatal).MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning).ReadFrom.Configuration(context.Configuration).Enrich.FromLogContext().WriteTo.Console(formatProvider: CultureInfo.InvariantCulture),
    preserveStaticLogger: true);

builder.Services.AddControllers(options => options.Filters.Add<SanitizeInputFilter>()).AddEndpoints();
builder.Services.AddOpenApi();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.AddHealthChecks().AddDbContextCheck<SiteFactoryDbContext>(name: "database");

WebApplication app = builder.Build();

// A wrong address in the settings stops the start with a clear message, and not every single request later.
app.Services.GetRequiredService<PublicReadOrigin>();
DatabaseSetup.Prepare(app.Services, app.Logger, app.Lifetime.ApplicationStopping);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseResponseCompression();
app.UseHttpsRedirection();
app.UseEndpointRules();

app.MapControllers();
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { ResponseWriter = PublicHealthResponse.WriteAsync });

app.Run();
