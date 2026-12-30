using System.Globalization;
using Carcinus.Application;
using Carcinus.Application.PublicRead;
using Carcinus.Endpoints;
using Carcinus.Endpoints.Filters;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Carcinus.Web;
using Carcinus.Web.Agents;
using Carcinus.Web.Discovery;
using Carcinus.Web.Filters;
using Carcinus.Web.Options;
using ErrorNotifier.Extensions.Logging;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Rewrite;
using Serilog;
using Serilog.Events;
using UAIX.AdaptiveInteroperability;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// ---- Logs and monitoring ----
// Release labels must identify the binaries actually running, even with older deployed settings.
builder.Configuration["ErrorNotifier:Release"] = $"v{SiteRelease.Version}";
// Serilog takes over all logging. Without writeToProviders it keeps every event to itself, and ErrorNotifier never hears of a fault.
builder.Logging.ClearProviders();
builder.Logging.AddErrorNotifier(builder.Configuration);
builder.Host.UseSerilog((context, log) =>
{
    // Database messages can repeat stored text. Every failure is written down by the site itself, with its kind and place.
    log.MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Fatal).MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
        .ReadFrom.Configuration(context.Configuration).Enrich.FromLogContext().Enrich.With<WithoutFullAddress>().WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);
    // The host does not keep what the program prints. These files do, for two weeks, whether or not a monitoring service is set up.
    if (context.HostingEnvironment.IsProduction() && context.Configuration.GetValue("Web:LogFolder", "logs") is { Length: > 0 } folder)
        log.WriteTo.File(Path.Combine(context.HostingEnvironment.ContentRootPath, folder, "carcinus-.log"), LogEventLevel.Warning, rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14, fileSizeLimitBytes: 5_000_000, rollOnFileSizeLimit: true, shared: true, formatProvider: CultureInfo.InvariantCulture);
}, preserveStaticLogger: true, writeToProviders: true);
builder.Services.Configure<ErrorNotifierIntegrationOptions>(builder.Configuration.GetSection(ErrorNotifierIntegrationOptions.SectionName));
builder.Services.AddHttpClient("ErrorNotifier.Extensions.Logging", client => client.Timeout = TimeSpan.FromSeconds(15))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

// ---- What the site is made of ----
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<AgentTools>();
builder.Services.AddSingleton<FooterStatisticsService>();
builder.Services.AddSingleton<ResearchSamples>();
builder.Services.AddHostedService(services => services.GetRequiredService<FooterStatisticsService>());
// Only the real site visits its own address, neither a developer's copy nor a test.
if (builder.Environment.IsProduction() && builder.Configuration.GetValue("Web:StayAwake", true)) builder.Services.AddHostedService<StayAwake>();
builder.Services.AddUaixAdaptiveInteroperability(options => options.CapabilityProfile = CarcinusAdaptiveInteropProfile.Create("https://carcinus.org"));

// ---- How it answers ----
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<SanitizeInputFilter>();
    options.Filters.Add<AgentProblemDetailsResultFilter>();
    options.Conventions.Add(new AgentAddresses.Reading());
}).AddEndpoints();
builder.Services.AddAntiforgery();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader().WithExposedHeaders("WWW-Authenticate", "Retry-After")));
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.AddResponseCaching();
builder.Services.AddHealthChecks().AddDbContextCheck<SiteFactoryDbContext>(name: "database");

WebApplication app = builder.Build();
DateTimeOffset startedAtUtc = DateTimeOffset.UtcNow;
// A wrong address in the settings stops the start with a clear message, and not every single page later.
app.Services.GetRequiredService<PublicReadOrigin>();
DatabaseSetup.Prepare(app.Services, app.Logger, app.Lifetime.ApplicationStopping);

// ---- The way of a request, from outside to inside ----
// Stamp responses with the actual running Web assembly release, including non-MVC responses.
app.UseSiteReleaseHeader();
// Capture the public path before exception handling, response caching, and internal URL rewrites.
app.UseMiddleware<FooterPageHitMiddleware>();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}
app.UseResponseCompression();
app.UseResponseCaching();
app.UseHttpsRedirection();
app.UseEndpointRules();
app.UseApiAddresses();
app.UseRewriter(new RewriteOptions().AddRedirect("^public/why/?$", "/why", StatusCodes.Status301MovedPermanently));
// Generated profile files are not an independent authority. Only the reviewed static demo is exempt.
app.UseWhen(ctx => !ctx.Request.Path.Value!.Replace('\\', '/').StartsWith("/public/", StringComparison.OrdinalIgnoreCase)
    && !string.Equals(ctx.Request.Path.Value, "/public", StringComparison.OrdinalIgnoreCase)
    || string.Equals(ctx.Request.Path.Value, "/public/teleodynamic-demo/teleodynamic-evaluation.json", StringComparison.Ordinal), branch =>
{
    branch.UseDefaultFiles();
    branch.UseStaticFiles();
});
app.UseCors();
app.UseHelpfulStatusPages();
// Callers are known by their key, which each action checks itself. The accounts of ASP.NET are not used.
app.UseRouting();

// ---- Addresses ----
app.MapControllers();
app.MapSitePages();
app.MapUaixAdaptiveInteroperability();
app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = PublicHealthResponse.WriteAsync });
// Independent release diagnostic; use the cached snapshot, never query SQL per request.
app.MapMethods("/health/version", [HttpMethods.Get, HttpMethods.Head], (HttpContext context, FooterStatisticsService statistics) =>
{
    context.Response.Headers.CacheControl = "no-store";
    FooterPageStatistics snapshot = statistics.GetStatistics("/");
    return Results.Ok(new
    {
        siteVersion = SiteRelease.Version,
        // Live rooms, browser sessions and waiting requests live in this process and end with it.
        startedAtUtc,
        databaseVersion = snapshot.DatabaseVersion,
        expectedDatabaseVersion = DatabaseSchemaVersion.CurrentVersion,
        databaseStatus = snapshot.State.ToString(),
        checkedAtUtc = snapshot.CheckedAtUtc
    });
});

app.Run();
