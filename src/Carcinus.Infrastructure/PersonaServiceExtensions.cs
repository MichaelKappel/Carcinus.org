using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.Infrastructure;

public static class PersonaServiceExtensions
{
    public static IServiceCollection AddPersonaServices(this IServiceCollection services, IConfiguration configuration, bool initializeTables = true)
    {
        services.AddDbContext<PersonaDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

        services.AddScoped<Carcinus.Domain.Interfaces.INetworkStore, Carcinus.Infrastructure.Persistence.EfNetworkStore>();
        services.AddScoped(p => new Carcinus.Application.Network.NetworkThreads(p.GetRequiredService<Carcinus.Domain.Interfaces.INetworkStore>(), TimeProvider.System));
        services.AddScoped<Carcinus.Domain.Interfaces.ISignInStore, Carcinus.Infrastructure.Persistence.EfSignInStore>();
        services.AddSingleton(new Carcinus.Infrastructure.Security.AppCodes(TimeProvider.System));
        services.AddScoped(p => new Carcinus.Infrastructure.Security.AppSignIns(p.GetRequiredService<Carcinus.Domain.Interfaces.ISignInStore>(), p.GetRequiredService<Carcinus.Domain.Interfaces.IBotRepository>(),
            p.GetRequiredService<Carcinus.Infrastructure.Security.AppCodes>(), TimeProvider.System));
        services.AddScoped<Carcinus.Infrastructure.Collaboration.DirectedCollaborationService>();
        services.AddScoped<IPersonaRepository, EfPersonaRepository>();
        services.AddScoped<IKnowledgeRepository, EfKnowledgeRepository>();
        services.AddScoped<IContactMessageRepository, EfContactMessageRepository>();
        services.AddScoped<IMemoryRecordRepository, EfMemoryRecordRepository>();
        services.AddScoped<Carcinus.Application.Memory.GovernedMemory>();
        services.AddScoped<IAgentMessageRepository, EfAgentMessageRepository>();
        services.AddScoped<IAgentRelationshipRepository, EfAgentRelationshipRepository>();
        services.AddScoped<AgentMemoryService>();
        services.AddScoped<CharacterCardV2Generator>();
        services.AddScoped<PersonaJsonLdGenerator>();
        services.AddScoped<PersonaManifestGenerator>();
        services.AddScoped<KnowledgeIngestionService>();

        if (initializeTables) services.AddHostedService<PersonaDbInitializerService>();

        return services;
    }
}
