using Carcinus.Application;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure;
using Carcinus.SiteFactory.Api.Hubs;
using Carcinus.SiteFactory.Api.Services;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) =>
    cfg.ReadFrom.Configuration(ctx.Configuration)
       .Enrich.FromLogContext()
       .Enrich.WithMachineName()
       .WriteTo.Console());

builder.Services.AddControllers(options =>
{
    options.Filters.Add<SanitizeInputFilter>();
}).AddApplicationPart(typeof(Carcinus.Infrastructure.PublicRead.PublicReadController).Assembly);
builder.Services.AddSignalR();
builder.Services.AddOpenApi();
builder.Services.AddHttpClient();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPersonaServices(builder.Configuration);
builder.Services.AddGrowthServices(builder.Configuration);
builder.Services.AddScoped<IDashboardNotifier, SignalRDashboardNotifier>();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});
builder.Services.AddHealthChecks()
    .AddDbContextCheck<SiteFactoryDbContext>(name: "database");

builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddHangfireServer();

builder.Services.AddHostedService<SitemapInvalidationService>();

var app = builder.Build();

app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.UseHangfireDashboard();
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
    db.Database.Migrate();
    var growthDb = scope.ServiceProvider.GetRequiredService<GrowthDbContext>();
    GrowthDbContextInitializer.EnsureTablesCreated(growthDb);
}

app.UseResponseCompression();
app.UseHttpsRedirection();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ContentSecurityPolicyMiddleware>();
app.UseMiddleware<StructuredErrorResponseMiddleware>();
app.UseMiddleware<AgentContentNegotiationMiddleware>();
app.UseMiddleware<RateLimitingMiddleware>();
app.UseMiddleware<AuditMiddleware>();
app.UseMiddleware<SiteVisitRecordingMiddleware>();

app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
app.MapHangfireDashboard();
app.MapHub<DashboardHub>("/dashboard-hub");

app.Run();
