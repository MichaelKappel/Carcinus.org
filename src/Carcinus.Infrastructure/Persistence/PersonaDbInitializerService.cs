using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Persistence;

public sealed class PersonaDbInitializerService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<PersonaDbInitializerService> _logger;

    public PersonaDbInitializerService(IServiceProvider services, ILogger<PersonaDbInitializerService> logger)
    {
        _services = services;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Task.Run(() => InitializeAsync(cancellationToken), cancellationToken);
        return Task.CompletedTask;
    }

    private async Task InitializeAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(3000, ct);
            _logger.LogInformation("PersonaDbInitializerService: starting table creation");
            using var scope = _services.CreateScope();
            PersonaDbContext db = scope.ServiceProvider.GetRequiredService<PersonaDbContext>();
            PersonaDbInitializer.EnsureTablesCreated(db);
            _logger.LogInformation("PersonaDbInitializerService: tables created successfully");
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "PersonaDbInitializerService: SQL error {Number} — retrying in 30s", ex.Number);
            _ = Task.Delay(30000, ct).ContinueWith(async _ => await InitializeAsync(ct), ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PersonaDbInitializerService: failed — {Type}: {Message}", ex.GetType().Name, ex.Message);
            throw;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
