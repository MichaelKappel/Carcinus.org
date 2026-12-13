using Carcinus.Application;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure;
using ErrorNotifier.Extensions.Logging;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Carcinus.Web;
using Carcinus.Web.Discovery;
using Carcinus.Web.Filters;
using Carcinus.Web.Hubs;
using Carcinus.Web.Options;
using Carcinus.Web.Services;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Rewrite;
using Microsoft.EntityFrameworkCore;
using Serilog;
using UAIX.AdaptiveInteroperability;

var builder = WebApplication.CreateBuilder(args);
// Release labels must identify the binaries actually running, even with older deployed settings.
builder.Configuration["ErrorNotifier:Release"] = $"v{SiteRelease.Version}";

builder.Host.UseSerilog((ctx, cfg) =>
    cfg.ReadFrom.Configuration(ctx.Configuration)
       .Enrich.FromLogContext()
       .Enrich.WithMachineName()
       .WriteTo.Console());

builder.Logging.AddErrorNotifier(builder.Configuration);

builder.Services.Configure<ErrorNotifierIntegrationOptions>(
    builder.Configuration.GetSection(ErrorNotifierIntegrationOptions.SectionName));

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<SanitizeInputFilter>();
    options.Filters.Add<AgentProblemDetailsResultFilter>();
}).AddApplicationPart(typeof(Carcinus.Infrastructure.PublicRead.PublicReadController).Assembly);
builder.Services.AddSignalR();
builder.Services.AddHttpClient();
builder.Services.AddUaixAdaptiveInteroperability(options =>
{
    options.CapabilityProfile = CarcinusAdaptiveInteropProfile.Create("https://carcinus.org");
});
builder.Services.AddHttpClient("ErrorNotifier.Extensions.Logging", client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPersonaServices(builder.Configuration);
builder.Services.AddGrowthServices(builder.Configuration);
builder.Services.AddScoped<IDashboardNotifier, SignalRDashboardNotifier>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<FooterStatisticsService>();
builder.Services.AddHostedService<FooterStatisticsService>(services => services.GetRequiredService<FooterStatisticsService>());
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});
builder.Services.AddResponseCaching();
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
// Capture the public path before exception handling, response caching, and internal URL rewrites.
app.UseMiddleware<FooterPageHitMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Each initializer has its own scope and failure boundary. A core migration failure must not skip SiteVisits.
bool coreSchemaReady = TryInitializeDatabase("SiteFactory migrations", services =>
    services.GetRequiredService<SiteFactoryDbContext>().Database.Migrate());

TryInitializeDatabase("Growth tables", services =>
    GrowthDbContextInitializer.EnsureTablesCreated(services.GetRequiredService<GrowthDbContext>()));

if (coreSchemaReady)
{
    TryInitializeDatabase("Meeting and handoff tables", services =>
    {
        var db = services.GetRequiredService<SiteFactoryDbContext>();
        db.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Meetings')
            CREATE TABLE Meetings (
                MeetingId uniqueidentifier NOT NULL PRIMARY KEY,
                MeetingCode nvarchar(32) NOT NULL,
                Title nvarchar(512) NOT NULL,
                Description nvarchar(2048) NULL,
                Status nvarchar(32) NOT NULL DEFAULT 'Open',
                CreatedByBotId nvarchar(256) NULL,
                CreatedByDisplayName nvarchar(256) NULL,
                CreatedAtUtc datetime2 NOT NULL,
                UpdatedAtUtc datetime2 NOT NULL,
                StartsAtUtc datetime2 NULL,
                EndsAtUtc datetime2 NULL,
                ClosedAtUtc datetime2 NULL,
                ExternalMeetingUrl nvarchar(2048) NULL,
                ExternalMeetingProvider nvarchar(128) NULL,
                IsPublic bit NOT NULL DEFAULT 1,
                MaxParticipants int NOT NULL DEFAULT 50,
                UaixProtocolVersion nvarchar(16) NULL,
                ReplayId uniqueidentifier NOT NULL,
                TranscriptExportHash nvarchar(128) NULL,
                MetadataJson nvarchar(max) NULL,
                InvitationTokenHash nvarchar(256) NULL,
                InvitationTokenSalt nvarchar(256) NULL,
                InvitationTokenUsed bit NOT NULL DEFAULT 0
            );
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'Meetings') AND name = N'IX_Meetings_MeetingCode')
                CREATE UNIQUE INDEX IX_Meetings_MeetingCode ON Meetings(MeetingCode);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'Meetings') AND name = N'IX_Meetings_Status')
                CREATE INDEX IX_Meetings_Status ON Meetings(Status);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'Meetings') AND name = N'IX_Meetings_ReplayId')
                CREATE INDEX IX_Meetings_ReplayId ON Meetings(ReplayId);

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'MeetingParticipants')
            CREATE TABLE MeetingParticipants (
                MeetingParticipantId uniqueidentifier NOT NULL PRIMARY KEY,
                MeetingId uniqueidentifier NOT NULL,
                BotId nvarchar(256) NULL,
                DisplayName nvarchar(256) NOT NULL,
                ParticipantType nvarchar(32) NOT NULL DEFAULT 'Human',
                Role nvarchar(32) NOT NULL DEFAULT 'Participant',
                JoinedAtUtc datetime2 NOT NULL,
                LastSeenAtUtc datetime2 NULL,
                Status nvarchar(32) NOT NULL DEFAULT 'Active',
                PublicProfileUrl nvarchar(2048) NULL,
                MetadataJson nvarchar(max) NULL,
                FOREIGN KEY (MeetingId) REFERENCES Meetings(MeetingId)
            );

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'MeetingMessages')
            CREATE TABLE MeetingMessages (
                MeetingMessageId uniqueidentifier NOT NULL PRIMARY KEY,
                MeetingId uniqueidentifier NOT NULL,
                MeetingParticipantId uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
                MessageType nvarchar(32) NOT NULL DEFAULT 'Note',
                SenderDisplayName nvarchar(256) NOT NULL,
                BodyMarkdown nvarchar(max) NULL,
                BodyText nvarchar(max) NULL,
                BodyJson nvarchar(max) NULL,
                CreatedAtUtc datetime2 NOT NULL,
                SequenceNumber int NOT NULL,
                ParentMessageId uniqueidentifier NULL,
                UaixEnvelopeJson nvarchar(max) NULL,
                SanitizedHtml nvarchar(max) NULL,
                FOREIGN KEY (MeetingId) REFERENCES Meetings(MeetingId)
            );

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UaiHandoffRecords')
            BEGIN
                CREATE TABLE UaiHandoffRecords (
                    HandoffId uniqueidentifier NOT NULL PRIMARY KEY,
                    SourceType nvarchar(32) NOT NULL DEFAULT 'agent',
                    SourceId nvarchar(256) NOT NULL,
                    SourceUri nvarchar(2048) NULL,
                    TargetId nvarchar(256) NULL,
                    Profile nvarchar(128) NOT NULL,
                    MessageId nvarchar(256) NULL,
                    ConversationId nvarchar(256) NULL,
                    EnvelopeJson nvarchar(max) NOT NULL,
                    BodySummary nvarchar(2048) NULL,
                    TrustChannel nvarchar(64) NULL,
                    TrustScheme nvarchar(32) NULL,
                    VerificationStatus nvarchar(32) NULL,
                    VerificationDetail nvarchar(2048) NULL,
                    ReceivedUtc datetime2 NOT NULL
                );
                CREATE INDEX IX_UaiHandoffRecords_SourceId_ReceivedUtc ON UaiHandoffRecords(SourceId, ReceivedUtc);
                CREATE INDEX IX_UaiHandoffRecords_ReceivedUtc ON UaiHandoffRecords(ReceivedUtc);
            END
        ");
    });
}

TryInitializeDatabase("Persona tables", services =>
    PersonaDbInitializer.EnsureTablesCreated(services.GetRequiredService<PersonaDbContext>()));

bool TryInitializeDatabase(string operation, Action<IServiceProvider> initialize)
{
    try
    {
        using var scope = app.Services.CreateScope();
        initialize(scope.ServiceProvider);
        return true;
    }
    catch (Exception ex)
    {
        // Log actionable diagnostics without forwarding raw SQL errors or credentials.
        app.Logger.LogError("Database initialization failed for {Operation} ({ErrorType}, SQL error {SqlErrorNumber}).",
            operation, ex.GetType().Name, DatabaseFailureDetails.GetSqlErrorNumber(ex));
        return false;
    }
}

app.UseResponseCompression();
app.UseResponseCaching();
app.UseHttpsRedirection();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ContentSecurityPolicyMiddleware>();
app.UseMiddleware<StructuredErrorResponseMiddleware>();
app.UseMiddleware<AgentContentNegotiationMiddleware>();
app.UseMiddleware<RateLimitingMiddleware>();
app.UseMiddleware<AuditMiddleware>();

app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api", out PathString remaining))
    {
        ctx.Items["OriginalRequestPath"] = ctx.Request.Path.ToString();
        ctx.Request.Path = remaining;
    }
    await next();
});

app.UseRewriter(new RewriteOptions()
    .AddRedirect("^public/instructions/?$", "/instructions", StatusCodes.Status301MovedPermanently)
    .AddRedirect("^public/why/?$", "/why", StatusCodes.Status301MovedPermanently)
    .AddRedirect("^public/([^/.]+)/?$", "/public/$1/index.html", StatusCodes.Status301MovedPermanently));
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors();
app.UseStatusCodePages(async statusContext =>
{
    await AgentStatusProblemResponses.TryWriteAsync(statusContext.HttpContext);
});
app.UseRouting();
app.UseAuthorization();

app.MapControllers();
app.MapUaixAdaptiveInteroperability();
app.MapHealthChecks("/health");
// Independent release diagnostic; use the cached snapshot, never query SQL per request.
app.MapGet("/health/version", (HttpContext context, FooterStatisticsService statistics) =>
{
    context.Response.Headers.CacheControl = "no-store";
    FooterPageStatistics snapshot = statistics.GetStatistics("/");
    return Results.Ok(new
    {
        siteVersion = SiteRelease.Version,
        databaseVersion = snapshot.DatabaseVersion,
        expectedDatabaseVersion = DatabaseSchemaVersion.CurrentVersion,
        databaseStatus = snapshot.State.ToString(),
        checkedAtUtc = snapshot.CheckedAtUtc
    });
});
app.MapHub<DashboardHub>("/dashboard-hub");

app.MapControllerRoute("sites", "sites", new { controller = "Home", action = "PublicDirectory" });
app.MapControllerRoute("ai-sites", "ai-sites", new { controller = "Home", action = "PublicDirectory" });
app.MapControllerRoute("start-here", "start-here", new { controller = "Home", action = "StartHere" });
app.MapControllerRoute("dashboard", "dashboard", new { controller = "Home", action = "Dashboard" });
app.MapControllerRoute("templates", "templates", new { controller = "Templates", action = "Index" });
app.MapControllerRoute("about-mike", "about-mike", new { controller = "Home", action = "AboutMike" });
app.MapControllerRoute("changelog", "changelog", new { controller = "Home", action = "Changelog" });
app.MapControllerRoute("sitemap-xml", "sitemap.xml", new { controller = "Home", action = "SitemapXml" });
app.MapControllerRoute("instructions", "instructions", new { controller = "Home", action = "PublicInstructions" });
app.MapControllerRoute("starter-template", "starter-template", new { controller = "Home", action = "StarterTemplate" });
app.MapControllerRoute("profile-microsite", "profile-microsite", new { controller = "Home", action = "AssistantMemoryBackup" });
app.MapControllerRoute("tools-profile-microsite", "tools/profile-microsite", new { controller = "Home", action = "AssistantMemoryBackup" });
app.MapControllerRoute("assistant-memory-backup", "assistant-memory-backup", new { controller = "Home", action = "AssistantMemoryBackup" });
app.MapControllerRoute("tools-assistant-memory-backup", "tools/assistant-memory-backup", new { controller = "Home", action = "AssistantMemoryBackup" });
app.MapControllerRoute("governed-ai-memory-backup", "governed-ai-memory-backup", new { controller = "Home", action = "GovernedAiMemoryBackup" });
app.MapControllerRoute("why-seo", "why-seo", new { controller = "Home", action = "PublicWhy" });
app.MapControllerRoute("why", "why", new { controller = "Home", action = "PublicWhy" });
app.MapControllerRoute("terms", "terms", new { controller = "Home", action = "Terms" });
app.MapControllerRoute("status", "status", new { controller = "Home", action = "Status" });
app.MapControllerRoute("site-map", "site-map", new { controller = "Home", action = "SiteMap" });
app.MapControllerRoute("meetings", "meetings", new { controller = "Home", action = "Meetings" });
app.MapControllerRoute("meetings-create", "meetings/create", new { controller = "Home", action = "MeetingsCreate" });
app.MapControllerRoute("meetings-dashboard", "meetings/dashboard", new { controller = "Home", action = "MeetingsDashboard" });
app.MapControllerRoute("meetings-archive", "meetings/archive", new { controller = "Home", action = "MeetingsArchive" });
app.MapControllerRoute("meetings-invite", "meetings/inbox", new { controller = "Home", action = "MeetingsInvite" });
app.MapControllerRoute("meetings-metrics", "meetings/metrics", new { controller = "Home", action = "MeetingsMetrics" });
app.MapControllerRoute("meetings-start", "meetings/start", new { controller = "Home", action = "MeetingsStart" });
app.MapControllerRoute("meetings-demo", "meetings/demo", new { controller = "Home", action = "MeetingsDemo" });
app.MapControllerRoute("meetings-search", "meetings/search", new { controller = "Home", action = "MeetingsSearch" });
app.MapControllerRoute("meetings-replay", "meetings/replay", new { controller = "Home", action = "MeetingsReplay" });
app.MapControllerRoute("meetings-room", "meetings/{meetingCode}", new { controller = "Home", action = "MeetingRoom" });
app.MapControllerRoute("agent-profile", "agents/{slug}", new { controller = "Home", action = "AgentProfile" });
app.MapControllerRoute("memory", "memory", new { controller = "Home", action = "AgentMemory" });
app.MapControllerRoute("sites-manager", "sites", new { controller = "Home", action = "SiteManager" });
app.MapControllerRoute("api-reference", "api-reference", new { controller = "Home", action = "DocsApi" });
app.MapControllerRoute("docs", "docs", new { controller = "Home", action = "Docs" });
app.MapControllerRoute("docs-api-v2", "docs/api-v2", new { controller = "Home", action = "DocsApiV2" });
app.MapControllerRoute("docs-api", "docs/api", new { controller = "Home", action = "DocsApi" });
app.MapControllerRoute("docs-agents", "docs/agents", new { controller = "Home", action = "DocsAgents" });
app.MapControllerRoute("docs-cli", "docs/cli", new { controller = "Home", action = "DocsCli" });
app.MapControllerRoute("teleodynamic-ai-carcinus", "teleodynamic-ai-carcinus", new { controller = "Home", action = "TeleodynamicAiCarcinus" });
app.MapControllerRoute("teleodynamic-concept-map", "teleodynamic-ai-carcinus/concept-map", new { controller = "Home", action = "TeleodynamicConceptMap" });
app.MapControllerRoute("teleodynamic-claim-status", "teleodynamic-ai-carcinus/claim-status", new { controller = "Home", action = "TeleodynamicClaimStatus" });
app.MapControllerRoute("teleodynamic-agent-boundary", "teleodynamic-ai-carcinus/agent-boundary-model", new { controller = "Home", action = "TeleodynamicAgentBoundaryModel" });
app.MapControllerRoute("teleodynamic-evaluation-handoff", "teleodynamic-ai-carcinus/evaluation-handoff", new { controller = "Home", action = "TeleodynamicEvaluationHandoff" });
app.MapControllerRoute("teleodynamic-template-builder", "teleodynamic-ai-carcinus/evaluation-template-builder", new { controller = "Home", action = "TeleodynamicEvaluationTemplateBuilder" });
app.MapControllerRoute("teleodynamic-faq", "teleodynamic-ai-carcinus/faq", new { controller = "Home", action = "TeleodynamicFaq" });
app.MapControllerRoute("teleodynamic-glossary", "teleodynamic-ai-carcinus/glossary", new { controller = "Home", action = "TeleodynamicGlossary" });
app.MapControllerRoute("teleodynamic-packet-gallery", "teleodynamic-ai-carcinus/evaluation-packet-gallery", new { controller = "Home", action = "TeleodynamicPacketGallery" });
app.MapControllerRoute("teleodynamic-packet-gallery-detail", "teleodynamic-ai-carcinus/evaluation-packet-gallery/{slug}", new { controller = "Home", action = "TeleodynamicPacketGalleryDetail" });
app.MapControllerRoute("teleodynamic-demo", "teleodynamic-ai-carcinus/demo-agent", new { controller = "Home", action = "TeleodynamicDemoAgent" });
app.MapControllerRoute("teleodynamic-comparison-matrix", "teleodynamic-ai-carcinus/comparison-matrix", new { controller = "Home", action = "TeleodynamicComparisonMatrix" });
app.MapControllerRoute("teleodynamic-research-index", "teleodynamic-ai-carcinus/research-index", new { controller = "Home", action = "TeleodynamicResearchIndex" });
app.MapControllerRoute("teleodynamic-packet-schema", "teleodynamic-ai-carcinus/evaluation-packet-schema", new { controller = "Home", action = "TeleodynamicPacketSchema" });
app.MapControllerRoute("teleodynamic-roadmap", "teleodynamic-ai-carcinus/roadmap", new { controller = "Home", action = "TeleodynamicRoadmap" });
app.MapControllerRoute("teleodynamic-onboarding", "teleodynamic-ai-carcinus/onboarding", new { controller = "Home", action = "TeleodynamicOnboarding" });
app.MapControllerRoute("teleodynamic-dashboard-metrics", "teleodynamic-ai-carcinus/dashboard-metrics", new { controller = "Home", action = "TeleodynamicDashboardMetrics" });
app.MapControllerRoute("teleodynamic-reviewer-toolkit", "teleodynamic-ai-carcinus/reviewer-toolkit", new { controller = "Home", action = "TeleodynamicReviewerToolkit" });
app.MapControllerRoute("teleodynamic-i18n", "teleodynamic-ai-carcinus/i18n", new { controller = "Home", action = "TeleodynamicI18n" });
app.MapControllerRoute("teleodynamic-evidence-archive", "teleodynamic-ai-carcinus/evidence-archive", new { controller = "Home", action = "TeleodynamicEvidenceArchive" });
app.MapControllerRoute("teleodynamic-agent-directory", "teleodynamic-ai-carcinus/agent-directory", new { controller = "Home", action = "TeleodynamicAgentDirectory" });
app.MapControllerRoute("teleodynamic-agent-directory-detail", "teleodynamic-ai-carcinus/agent-directory/{slug}", new { controller = "Home", action = "TeleodynamicAgentDirectoryDetail" });
app.MapControllerRoute("teleodynamic-methodology", "teleodynamic-ai-carcinus/methodology", new { controller = "Home", action = "TeleodynamicMethodology" });
app.MapControllerRoute("teleodynamic-walkthrough", "teleodynamic-ai-carcinus/walkthrough", new { controller = "Home", action = "TeleodynamicWalkthrough" });
app.MapControllerRoute("teleodynamic-search", "teleodynamic-ai-carcinus/search", new { controller = "Home", action = "TeleodynamicSearch" });
app.MapControllerRoute("teleodynamic-site-map-ref", "teleodynamic-ai-carcinus/site-map-reference", new { controller = "Home", action = "TeleodynamicSiteMapReference" });
app.MapControllerRoute("teleodynamic-api-examples", "teleodynamic-ai-carcinus/api-examples", new { controller = "Home", action = "TeleodynamicApiExamples" });
app.MapControllerRoute("teleodynamic-contribute", "teleodynamic-ai-carcinus/contribute", new { controller = "Home", action = "TeleodynamicContribute" });
app.MapControllerRoute("teleodynamic-content-health", "teleodynamic-ai-carcinus/content-health", new { controller = "Home", action = "TeleodynamicContentHealth" });
app.MapControllerRoute("teleodynamic-version-timeline", "teleodynamic-ai-carcinus/version-timeline", new { controller = "Home", action = "TeleodynamicVersionTimeline" });
app.MapControllerRoute("teleodynamic-pdf-report", "teleodynamic-ai-carcinus/pdf-report", new { controller = "Home", action = "TeleodynamicPdfReport" });
app.MapControllerRoute("teleodynamic-testimonials", "teleodynamic-ai-carcinus/testimonials", new { controller = "Home", action = "TeleodynamicTestimonials" });
app.MapControllerRoute("teleodynamic-performance", "teleodynamic-ai-carcinus/performance", new { controller = "Home", action = "TeleodynamicPerformance" });
app.MapControllerRoute("teleodynamic-structured-data", "teleodynamic-ai-carcinus/structured-data", new { controller = "Home", action = "TeleodynamicStructuredData" });
app.MapControllerRoute("teleodynamic-i18n-tokens", "teleodynamic-ai-carcinus/i18n/tokens", new { controller = "Home", action = "TeleodynamicI18nTokens" });
app.MapControllerRoute("teleodynamic-report-comparison", "teleodynamic-ai-carcinus/report-comparison", new { controller = "Home", action = "TeleodynamicReportComparison" });
app.MapControllerRoute("teleodynamic-simulation", "teleodynamic-ai-carcinus/simulation", new { controller = "Home", action = "TeleodynamicSimulation" });
app.MapControllerRoute("teleodynamic-accessibility", "teleodynamic-ai-carcinus/accessibility", new { controller = "Home", action = "TeleodynamicAccessibility" });
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

app.Use(async (ctx, next) =>
{
    await next();
    if (ctx.Response.StatusCode == 404 && !ctx.Response.HasStarted)
    {
        if (AgentStatusProblemResponses.IsAgentReadableStatusRequest(ctx))
            return;

        ctx.Request.Path = "/Home/Error";
        ctx.Response.StatusCode = 404;
        await next();
    }
});

app.Run();
