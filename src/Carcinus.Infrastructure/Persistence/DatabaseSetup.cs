using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.Persistence;

/// <summary>Brings the database up to date when a host starts. Every host calls it, so there is one order of steps.</summary>
public static class DatabaseSetup
{
    public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(30);

    /// <summary>Tries once before the first request. If a step fails, the host starts anyway and the steps are tried again until they succeed.</summary>
    public static void Prepare(IServiceProvider services, ILogger logger, CancellationToken stopping, TimeSpan? retryAfter = null)
    {
        if (Run(services, logger, LogLevel.Error)) return;
        _ = Task.Run(async () =>
        {
            do await Task.Delay(retryAfter ?? RetryAfter, stopping);
            // The first failure was reported. An outage of an hour must not send a hundred more reports.
            while (!Run(services, logger, LogLevel.Debug));
            logger.LogWarning("The database set-up that failed at the start has now succeeded.");
        }, stopping);
    }

    // Each step has its own scope and its own failure, so that one that fails does not hide the next.
    private static bool Run(IServiceProvider services, ILogger logger, LogLevel failure)
    {
        bool core = Step("SiteFactory migrations", s => s.GetRequiredService<SiteFactoryDbContext>().Database.Migrate());
        bool growth = Step("Growth tables", s => GrowthDbContextInitializer.EnsureTablesCreated(s.GetRequiredService<GrowthDbContext>()));
        bool meetings = core && Step("Meeting and handoff tables", s => MeetingSchemaInitializer.EnsureTablesCreated(s.GetRequiredService<SiteFactoryDbContext>()));
        bool personas = Step("Persona tables", s => PersonaDbInitializer.EnsureTablesCreated(s.GetRequiredService<PersonaDbContext>()));
        return core && growth && meetings && personas;

        bool Step(string operation, Action<IServiceProvider> initialize)
        {
            try
            {
                using IServiceScope scope = services.CreateScope();
                initialize(scope.ServiceProvider);
                return true;
            }
            catch (Exception e)
            {
                // Enough to act on, without raw SQL messages or a connection string.
                logger.Log(failure, "Database set-up failed at {Operation} ({ErrorType}, SQL error {SqlErrorNumber}).", operation, e.GetType().Name, DatabaseFailureDetails.GetSqlErrorNumber(e));
                return false;
            }
        }
    }
}
