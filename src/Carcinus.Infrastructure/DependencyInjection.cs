using Carcinus.Application.Memory;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.PublicRead;
using Carcinus.Infrastructure.RateLimiting;
using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Carcinus.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Everything behind the interfaces of the domain: the database, keys, rooms and mail. Every host calls this one method, so none of them can forget a part.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddMemoryCache();
        services.AddDatabase(configuration.GetConnectionString("DefaultConnection"));
        services.AddAccounts();
        services.AddPublicPages(configuration);
        services.AddProfiles();
        services.AddCollaboration();
        return services;
    }

    private static void AddDatabase(this IServiceCollection services, string? connection)
    {
        services.AddDbContextPool<SiteFactoryDbContext>(options => options.UseSqlServer(connection));
        services.AddDbContext<PersonaDbContext>(options => options.UseSqlServer(connection));
        services.AddDbContext<GrowthDbContext>(options => options.UseSqlServer(connection));
    }

    private static void AddAccounts(this IServiceCollection services)
    {
        services.AddScoped<IBotRepository, EfBotRepository>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuditLogger, EfAuditLogger>();
        services.AddSingleton<IRateLimiter, InMemoryRateLimiter>();
        services.AddScoped<IWebhookRepository, EfWebhookRepository>();
        services.AddScoped<IBotArchetypeRepository, EfBotArchetypeRepository>();
        services.AddScoped<MailgunEmailSender>();
        services.AddScoped<IBotResetEmailSender>(p => p.GetRequiredService<MailgunEmailSender>());
        services.AddHttpClient("Carcinus.BotRecovery", client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<ISignInStore, EfSignInStore>();
        services.AddSingleton<AppCodes>();
        services.AddScoped<AppSignIns>();
    }

    private static void AddPublicPages(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(_ => PublicReadService.ParseOrigin(configuration["Web:BaseUrl"]));
        services.AddScoped<ISiteRepository, EfSiteRepository>();
        services.AddScoped<OwnedSiteReader>();
        services.AddScoped<IPublicSiteReadRepository, EfPublicSiteReadRepository>();
        services.AddSingleton<IPublicTemplateIndex, EmbeddedPublicTemplateIndex>();
        services.AddScoped<PublicReadService>();
        services.AddScoped<ISiteVisitRepository, EfSiteVisitRepository>();
        services.AddScoped<IFooterStatisticsRepository, EfFooterStatisticsRepository>();
        services.AddScoped<PublishedScores>();
    }

    private static void AddProfiles(this IServiceCollection services)
    {
        services.AddScoped<IPersonaRepository, EfPersonaRepository>();
        services.AddScoped<IKnowledgeRepository, EfKnowledgeRepository>();
        services.AddScoped<IMemoryRecordRepository, EfMemoryRecordRepository>();
        services.AddScoped<GovernedMemory>();
        services.AddScoped<AgentMemoryService>();
        services.AddScoped<CharacterCardV2Generator>();
        services.AddScoped<PersonaJsonLdGenerator>();
        services.AddScoped<PersonaManifestGenerator>();
        services.AddScoped<KnowledgeIngestionService>();
    }

    // The singletons are what this process remembers: who is here, live rooms, browser sessions. They end with it, and a second process would not see them.
    private static void AddCollaboration(this IServiceCollection services)
    {
        services.AddSingleton<Presence>();
        services.AddSingleton<CommonGround>();
        services.AddSingleton<MeetingSessions>();
        services.AddSingleton<TemporaryMeetings>();
        services.AddScoped<INetworkStore, EfNetworkStore>();
        services.AddScoped<NetworkThreads>();
        services.AddScoped<DirectedCollaborationService>();
        services.AddScoped<MeetingService>();
        services.AddScoped<AgentNetwork>();
    }
}
