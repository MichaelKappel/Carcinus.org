using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.PublicRead;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Behaviors;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Publishing;
using Carcinus.Infrastructure.RateLimiting;
using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Carcinus.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContextPool<SiteFactoryDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("DefaultConnection"),
                sql => sql.MigrationsAssembly(typeof(SiteFactoryDbContext).Assembly.FullName)));

        services.AddScoped<IBotRepository, EfBotRepository>();
        services.AddScoped<ISiteRepository, EfSiteRepository>();
        services.AddScoped<IPublicSiteReadRepository, EfPublicSiteReadRepository>();
        services.AddSingleton<IPublicTemplateIndex, EmbeddedPublicTemplateIndex>();
        services.AddSingleton(_ => PublicReadService.ParseOrigin(configuration["Web:BaseUrl"]));
        services.AddScoped<PublicReadService>();
        services.AddScoped<Carcinus.Infrastructure.Collaboration.MeetingService>();
        services.AddScoped<Carcinus.Application.Queries.Sites.OwnedSiteReader>();
        services.AddScoped<IAuditLogger, EfAuditLogger>();
        services.TryAddScoped<IDashboardNotifier, DisabledDashboardNotifier>();
        services.AddScoped<ISitePublisher, FileSystemSitePublisher>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddSingleton<IRateLimiter, InMemoryRateLimiter>();
        services.AddSingleton(new Carcinus.Infrastructure.Collaboration.Presence(TimeProvider.System));
        services.AddSingleton<Carcinus.Infrastructure.Collaboration.CommonGround>();
        services.AddScoped<IJsonLdService, JsonLdService>();
        services.AddScoped<IEmailSender, BackgroundEmailSender>();
        services.AddScoped<MailgunEmailSender>();
        services.AddHttpClient("Carcinus.BotRecovery", client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IBotResetEmailSender>(sp => sp.GetRequiredService<MailgunEmailSender>());
        services.AddScoped<IWebhookRepository, EfWebhookRepository>();
        services.AddScoped<IWebhookDispatcher, HangfireWebhookDispatcher>();

        services.TryAddScoped<SanitizeInputFilter>();

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));

        services.Configure<PublishOptions>(configuration.GetSection("Publishing"));

        return services;
    }
}
