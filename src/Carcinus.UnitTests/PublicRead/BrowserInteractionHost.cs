using System.Net;
using Carcinus.Application.Memory;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.PublicRead;
using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Services;
using Carcinus.Web;
using Carcinus.Web.Controllers;
using Carcinus.Web.Controllers.Api.V2;
using Carcinus.Web.Controllers.Api;
using Carcinus.Web.Filters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Carcinus.UnitTests.PublicRead;

/// <summary>Loopback MVC fixture with disposable stores. No production startup, external integrations or SQL.</summary>
public static class BrowserInteractionHost
{
    public static WebApplication Create()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = [], ApplicationName = typeof(AgentReadbackController).Assembly.GetName().Name,
            EnvironmentName = "Testing"
        });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        IServiceCollection services = builder.Services;
        String id = Guid.NewGuid().ToString("N");
        services.AddDbContext<SiteFactoryDbContext>(options => options.UseInMemoryDatabase("sites-" + id));
        services.AddDbContext<PersonaDbContext>(options => options.UseInMemoryDatabase("personas-" + id));
        services.AddScoped<IBotRepository, EfBotRepository>();
        services.AddScoped<ISiteRepository, EfSiteRepository>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IPersonaRepository, EfPersonaRepository>();
        services.AddScoped<IKnowledgeRepository, EfKnowledgeRepository>();
        services.AddScoped<IMemoryRecordRepository, EfMemoryRecordRepository>();
        services.AddScoped<IPublicSiteReadRepository, EfPublicSiteReadRepository>();
        services.AddSingleton<IPublicTemplateIndex, EmbeddedPublicTemplateIndex>();
        services.AddSingleton(_ => PublicReadService.ParseOrigin(builder.Configuration["Web:BaseUrl"]));
        services.AddScoped<PublicReadService>();
        services.AddScoped<AgentMemoryService>();
        services.AddScoped<CharacterCardV2Generator>();
        services.AddScoped<KnowledgeIngestionService>();
        services.AddScoped<GovernedMemory>();
        services.AddScoped<INetworkStore, EfNetworkStore>();
        services.AddScoped(p => new Carcinus.Application.Network.NetworkThreads(p.GetRequiredService<INetworkStore>(), TimeProvider.System));
        services.AddScoped<ISignInStore, EfSignInStore>();
        services.AddSingleton(new AppCodes(TimeProvider.System));
        services.AddScoped(p => new AppSignIns(p.GetRequiredService<ISignInStore>(), p.GetRequiredService<IBotRepository>(), p.GetRequiredService<AppCodes>(), TimeProvider.System));
        services.AddScoped<AgentNetwork>();
        services.AddScoped<MeetingService>();
        services.AddScoped<DirectedCollaborationService>();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAntiforgery();
        services.AddSingleton(new Carcinus.Infrastructure.Collaboration.MeetingSessions(TimeProvider.System));
        services.AddSingleton(_ => new Carcinus.Infrastructure.Collaboration.TemporaryMeetings(TimeProvider.System));
        services.AddMemoryCache();
        services.AddSingleton<FooterStatisticsService>();
        services.AddMediatR(options => options.RegisterServicesFromAssemblyContaining<Carcinus.Application.Queries.Content.GetLlmstxtQuery>());
        services.AddResponseCaching();
        services.AddControllersWithViews(options =>
        {
            options.Filters.Add<SanitizeInputFilter>();
            options.Filters.Add<AgentProblemDetailsResultFilter>();
        }).AddApplicationPart(typeof(PublicReadController).Assembly)
          .ConfigureApplicationPartManager(parts => parts.FeatureProviders.Add(new SelectedControllers()));

        WebApplication app = builder.Build();
        app.UseSiteReleaseHeader();
        app.UseResponseCaching();
        app.UseMiddleware<ContentSecurityPolicyMiddleware>();
        app.UseMiddleware<StructuredErrorResponseMiddleware>();
        app.Use(async (context, next) =>
        {
            context.Items["Carcinus.WebSurface"] = true;
            if (context.Request.Path.StartsWithSegments("/api", out PathString remaining))
            {
                context.Items["OriginalRequestPath"] = context.Request.Path.ToString();
                context.Request.Path = remaining;
            }
            await next();
        });
        app.UseRouting();
        // Serve exactly the shipped adapter, without exposing the test output directory.
        app.MapGet("/js/agent-site-tools.js", () => Results.File(
            Path.Combine(AppContext.BaseDirectory, "BrowserFixtures", "agent-site-tools.js"), "text/javascript"));
        app.MapControllers();
        app.MapControllerRoute("home", "", new { controller = "Home", action = "Index" });
        app.MapControllerRoute("test-sitemap.xml", "sitemap.xml", new { controller = "Home", action = "SitemapXml" });
        app.MapControllerRoute("test-site-map", "site-map", new { controller = "Home", action = "SiteMap" });
        app.MapControllerRoute("test-ai-sites", "ai-sites", new { controller = "Home", action = "PublicDirectory" });
        app.MapControllerRoute("test-sites", "sites", new { controller = "Home", action = "PublicDirectory" });
        app.MapControllerRoute("test-profile-microsite", "profile-microsite", new { controller = "Home", action = "AssistantMemoryBackup" });
        app.MapControllerRoute("test-docs", "docs", new { controller = "Home", action = "Docs" });
        app.MapControllerRoute("test-why-seo", "why-seo", new { controller = "Home", action = "PublicWhy" });
        app.MapControllerRoute("test-docs/api", "docs/api", new { controller = "Home", action = "DocsApi" });
        app.MapControllerRoute("test-docs/api-v2", "docs/api-v2", new { controller = "Home", action = "DocsApiV2" });
        app.MapControllerRoute("test-assistant-memory-backup", "assistant-memory-backup", new { controller = "Home", action = "AssistantMemoryBackup" });
        app.MapControllerRoute("test-meetings", "meetings", new { controller = "Home", action = "Meetings" });
        app.MapControllerRoute("test-changelog", "changelog", new { controller = "Home", action = "Changelog" });
        app.MapControllerRoute("test-terms", "terms", new { controller = "Home", action = "Terms" });
        app.MapControllerRoute("test-about-mike", "about-mike", new { controller = "Home", action = "AboutMike" });
        app.MapControllerRoute("test-starter-template", "starter-template", new { controller = "Home", action = "StarterTemplate" });
        app.MapControllerRoute("test-status", "status", new { controller = "Home", action = "Status" });
        app.MapControllerRoute("test-governed-ai-memory-backup", "governed-ai-memory-backup", new { controller = "Home", action = "GovernedAiMemoryBackup" });
        app.MapControllerRoute("test-dashboard", "dashboard", new { controller = "Home", action = "Dashboard" });
        app.MapControllerRoute("docs-agents", "docs/agents", new { controller = "Home", action = "DocsAgents" });
        app.MapControllerRoute("instructions", "instructions", new { controller = "Home", action = "PublicInstructions" });
        app.MapControllerRoute("docs-cli", "docs/cli", new { controller = "Home", action = "DocsCli" });
        app.MapControllerRoute("meetings-create", "meetings/create", new { controller = "Home", action = "MeetingsCreate" });
        app.MapControllerRoute("meetings-room", "meetings/{meetingCode}", new { controller = "Home", action = "MeetingRoom" });
        app.MapControllerRoute("memory", "memory", new { controller = "Home", action = "AgentMemory" });
        app.Lifetime.ApplicationStarted.Register(() => app.Configuration["Web:BaseUrl"] = app.Urls.Single());
        return app;
    }

    private sealed class SelectedControllers : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
        {
            Type[] selected = [typeof(Carcinus.Web.Controllers.SeoController), typeof(TemplatesController), typeof(ProfileAnswersController), typeof(AgentContentController), typeof(AiAgentDiscoveryController),
                typeof(AgentReadbackController), typeof(AgentBootstrapController), typeof(HomeController),
                typeof(TemporaryMeetingController), typeof(Carcinus.Web.Controllers.V2.NetworkController), typeof(Carcinus.Web.Controllers.NetworkPagesController), typeof(Carcinus.Web.Controllers.McpController), typeof(Carcinus.Web.Controllers.OAuthController), typeof(DirectedCollaborationController), typeof(Carcinus.Web.Controllers.V2.TemporaryMeetingApiController), typeof(MeetingSessionController), typeof(MeetingsController), typeof(CollaborationBrowserController), typeof(EvidenceBrowserController), typeof(EvidenceIntakeBrowserController),
                typeof(MemoryBrowserController), typeof(PublicReadController)];
            foreach (System.Reflection.TypeInfo controller in feature.Controllers.ToArray())
                if (!selected.Contains(controller.AsType())) feature.Controllers.Remove(controller);
        }
    }
}
