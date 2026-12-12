using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.Infrastructure;

public static class GrowthServiceExtensions
{
    public static IServiceCollection AddGrowthServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<GrowthDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("DefaultConnection")));

        services.AddScoped<ISiteVisitRepository, EfSiteVisitRepository>();
        services.AddScoped<IFooterStatisticsRepository, EfFooterStatisticsRepository>();
        services.AddScoped<IBotLifecycleEventRepository, EfBotLifecycleEventRepository>();
        services.AddScoped<IBotArchetypeRepository, EfBotArchetypeRepository>();
        services.AddScoped<SeoMetadataService>();
        services.AddScoped<QualityScoreService>();
        services.AddScoped<GrowthScoreService>();
        services.AddScoped<QuarantineService>();
        services.AddScoped<IScopedTokenService, ScopedTokenService>();

        return services;
    }
}
