using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.Infrastructure;

public static class PersonaServiceExtensions
{
    public static IServiceCollection AddPersonaServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<PersonaDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

        services.AddScoped<IPersonaRepository, EfPersonaRepository>();
        services.AddScoped<IKnowledgeRepository, EfKnowledgeRepository>();
        services.AddScoped<IContactMessageRepository, EfContactMessageRepository>();
        services.AddScoped<IMemoryRecordRepository, EfMemoryRecordRepository>();
        services.AddScoped<IAgentMessageRepository, EfAgentMessageRepository>();
        services.AddScoped<IAgentRelationshipRepository, EfAgentRelationshipRepository>();
        services.AddScoped<AgentMemoryService>();
        services.AddScoped<CharacterCardV2Generator>();
        services.AddScoped<PersonaJsonLdGenerator>();
        services.AddScoped<PersonaManifestGenerator>();
        services.AddScoped<KnowledgeIngestionService>();

        services.AddHostedService<PersonaDbInitializerService>();

        return services;
    }
}
