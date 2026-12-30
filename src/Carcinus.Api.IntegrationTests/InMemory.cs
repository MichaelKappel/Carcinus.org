using Carcinus.Application;
using Carcinus.Application.Messaging;
using Carcinus.Infrastructure;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.Api.IntegrationTests;

/// <summary>The real registrations of the program, with a database in memory. Whatever a host resolves, a test resolves the same way.</summary>
public sealed class InMemory : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly IServiceScope scope;

    public InMemory()
    {
        IConfigurationRoot settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Web:BaseUrl"] = "https://carcinus.org" }).Build();
        IServiceCollection services = new ServiceCollection().AddSingleton<IConfiguration>(settings).AddLogging();
        services.AddApplication().AddInfrastructure(settings);
        string name = Guid.NewGuid().ToString("N");
        Replace<SiteFactoryDbContext>(services, name);
        Replace<PersonaDbContext>(services, name);
        Replace<GrowthDbContext>(services, name);
        // What a host would only notice when somebody asks is found here: a missing registration, or a shared service that holds on to a request.
        provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        scope = provider.CreateScope();
    }

    public T Get<T>() where T : notnull => scope.ServiceProvider.GetRequiredService<T>();
    public Task<T> Send<T>(IRequest<T> request) => Get<ISender>().Send(request);

    /// <summary>The database as the next request would find it.</summary>
    public SiteFactoryDbContext Fresh() => provider.CreateScope().ServiceProvider.GetRequiredService<SiteFactoryDbContext>();

    internal static void Replace<T>(IServiceCollection services, string name) where T : DbContext
    {
        foreach (ServiceDescriptor d in services.Where(d => d.ServiceType == typeof(T) || d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(T))).ToArray()) services.Remove(d);
        services.AddDbContext<T>(options => options.UseInMemoryDatabase(name).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
    }

    public void Dispose()
    {
        scope.Dispose();
        provider.Dispose();
    }
}
