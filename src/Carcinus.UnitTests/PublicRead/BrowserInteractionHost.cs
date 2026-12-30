using System.Net;
using System.Reflection;
using Carcinus.Application;
using Carcinus.Endpoints;
using Carcinus.Endpoints.Controllers;
using Carcinus.Endpoints.Filters;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Carcinus.Web;
using Carcinus.Web.Agents;
using Carcinus.Web.Controllers;
using Carcinus.Web.Controllers.Api;
using Carcinus.Web.Controllers.V2;
using Carcinus.Web.Filters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Carcinus.UnitTests.PublicRead;

/// <summary>The website on a real local port with the services of the program and a disposable store. It reaches no database, no mail and no other site.</summary>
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
        builder.Host.UseDefaultServiceProvider(options => { options.ValidateOnBuild = true; options.ValidateScopes = true; });
        IServiceCollection services = builder.Services;
        services.AddApplication().AddInfrastructure(builder.Configuration);
        string name = Guid.NewGuid().ToString("N");
        Store<SiteFactoryDbContext>(services, name);
        Store<PersonaDbContext>(services, name);
        Store<GrowthDbContext>(services, name);
        services.AddScoped<AgentTools>();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAntiforgery();
        services.AddSingleton<FooterStatisticsService>();
        services.AddResponseCaching();
        services.AddControllersWithViews(options =>
        {
            options.Filters.Add<SanitizeInputFilter>();
            options.Filters.Add<AgentProblemDetailsResultFilter>();
        }).AddEndpoints()
          .ConfigureApplicationPartManager(parts => parts.FeatureProviders.Add(new SelectedControllers()));

        WebApplication app = builder.Build();
        app.UseSiteReleaseHeader();
        app.UseResponseCaching();
        app.UseMiddleware<ContentSecurityPolicyMiddleware>();
        app.UseMiddleware<StructuredErrorResponseMiddleware>();
        app.UseApiAddresses();
        app.UseHelpfulStatusPages();
        app.UseRouting();
        // Serve exactly the shipped adapter, without exposing the test output directory.
        app.MapGet("/js/agent-site-tools.js", () => Results.File(
            Path.Combine(AppContext.BaseDirectory, "BrowserFixtures", "agent-site-tools.js"), "text/javascript"));
        app.MapControllers();
        app.MapSitePages();
        app.Lifetime.ApplicationStarted.Register(() => app.Configuration["Web:BaseUrl"] = app.Urls.Single());
        return app;
    }

    private static void Store<T>(IServiceCollection services, string name) where T : DbContext
    {
        foreach (ServiceDescriptor d in services.Where(d => d.ServiceType == typeof(T) || d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(T))).ToArray()) services.Remove(d);
        services.AddDbContext<T>(options => options.UseInMemoryDatabase(name).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
    }

    private sealed class SelectedControllers : IApplicationFeatureProvider<ControllerFeature>
    {
        private static readonly Type[] Selected =
        [
            typeof(AgentBootstrapController), typeof(AgentContentController), typeof(AgentReadbackController), typeof(AgentSkillsController), typeof(AiAgentDiscoveryController),
            typeof(CollaborationBrowserController), typeof(DirectedCollaborationController), typeof(EvidenceBrowserController), typeof(EvidenceIntakeBrowserController), typeof(HomeController),
            typeof(McpController), typeof(MeetController), typeof(MeetingsController), typeof(MeetingSessionController), typeof(MemoryBrowserController), typeof(NetworkController),
            typeof(NetworkPagesController), typeof(OAuthController), typeof(ProfileAnswersController), typeof(ProfileFormController), typeof(PublicPageController), typeof(PublicReadController),
            typeof(Carcinus.Web.Controllers.SeoController), typeof(SitemapController), typeof(TemplatesController), typeof(TemporaryMeetingApiController), typeof(TemporaryMeetingController)
        ];

        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
        {
            foreach (TypeInfo controller in feature.Controllers.Where(c => !Selected.Contains(c.AsType())).ToArray()) feature.Controllers.Remove(controller);
        }
    }
}
