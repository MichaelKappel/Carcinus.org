using System.Data.Common;
using System.Net;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Web.Controllers;
using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Carcinus.UnitTests.WholeSite;

// The site's own Program with its whole pipeline, as deployed. Only the database engine and the job server are replaced: one
// relational database in memory, so that queries are really translated and run. It says nothing about SQL Server's own behavior.
public sealed class WholeSite : WebApplicationFactory<HomeController>
{
    private readonly SqliteConnection kept = Open();

    private static SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source=site-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        connection.Open();
        return connection;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Fatal");
        builder.UseSetting("ErrorNotifier:Enabled", "false");
        builder.UseSetting("Web:BaseUrl", "https://carcinus.org");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            Swap<SiteFactoryDbContext>(services);
            Swap<PersonaDbContext>(services);
            Swap<GrowthDbContext>(services);
            foreach (var job in services.Where(d => d.ServiceType == typeof(IHostedService) && (d.ImplementationFactory?.Method.DeclaringType ?? d.ImplementationType)?.FullName?.Contains("Hangfire") == true).ToArray()) services.Remove(job);
            // A test never calls the live site, whose address it bears.
            foreach (var job in services.Where(d => d.ImplementationType == typeof(Carcinus.Infrastructure.Collaboration.StayAwake)).ToArray()) services.Remove(job);
            services.RemoveAll<JobStorage>();
            services.RemoveAll<IBackgroundJobClient>();
            services.AddSingleton<IBackgroundJobClient, NoJobs>();
            services.AddSingleton<IStartupFilter, CallerAddress>();
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = builder.Build();
        using (var scope = host.Services.CreateScope())
            foreach (DbContext db in new DbContext[] { scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>(), scope.ServiceProvider.GetRequiredService<PersonaDbContext>(), scope.ServiceProvider.GetRequiredService<GrowthDbContext>() })
                foreach (string sql in db.Database.GenerateCreateScript().Split(";\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(s => s.Length > 1))
                    try { using var command = kept.CreateCommand(); command.CommandText = sql; command.ExecuteNonQuery(); }
                    // Two contexts can describe the same table.
                    catch (SqliteException e) when (e.Message.Contains("already exists")) { }
        host.Start();
        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) kept.Dispose();
    }

    private void Swap<T>(IServiceCollection services) where T : DbContext
    {
        foreach (var d in services.Where(d => d.ServiceType == typeof(T) || d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(T))).ToArray()) services.Remove(d);
        services.AddDbContext<T>(options => options.UseSqlite(kept.ConnectionString).AddInterceptors(new ExactText(), AlsoForSqlServer<T>.Same, new Counted()).ReplaceService<IModelCustomizer, ForSqlite>());
    }

    /// <summary>Counts what is asked of the database.</summary>
    internal sealed class Counted : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        private static int commands;
        public static int Commands => Volatile.Read(ref commands);
        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData data, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            Interlocked.Increment(ref commands);
            return new(result);
        }
    }

    // The key exchange names a SQL Server collation. Here it means the same: compare exactly.
    private sealed class ExactText : Microsoft.EntityFrameworkCore.Diagnostics.DbConnectionInterceptor
    {
        public override void ConnectionOpened(DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.ConnectionEndEventData data) => ((SqliteConnection)connection).CreateCollation("Latin1_General_100_BIN2", string.CompareOrdinal);
        public override Task ConnectionOpenedAsync(DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.ConnectionEndEventData data, CancellationToken ct = default) { ConnectionOpened(connection, data); return Task.CompletedTask; }
    }

    // Column types and defaults in the model are written for SQL Server.
    private sealed class ForSqlite(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
    {
        public override void Customize(ModelBuilder model, DbContext context)
        {
            base.Customize(model, context);
            foreach (var entity in model.Model.GetEntityTypes())
            {
                entity.SetIsTableExcludedFromMigrations(false);
                foreach (var property in entity.GetProperties())
                {
                    property.SetDefaultValueSql(property.Name is "PeriodStart" or "PeriodEnd" ? "'0001-01-01 00:00:00'" : null);
                    property.SetComputedColumnSql(null);
                    property.SetColumnType(null);
                    if (property.IsConcurrencyToken && property.ClrType == typeof(byte[])) { property.IsConcurrencyToken = false; property.IsNullable = true; property.ValueGenerated = ValueGenerated.Never; }
                }
            }
        }
    }

    private sealed class NoJobs : IBackgroundJobClient
    {
        public string Create(Hangfire.Common.Job job, Hangfire.States.IState state) => Guid.NewGuid().ToString("N");
        public bool ChangeState(string jobId, Hangfire.States.IState state, string expectedState) => true;
    }

    public const string AddressHeader = "X-Test-Address";

    // In a test every request comes from nowhere. Limits need to tell callers apart.
    private sealed class CallerAddress : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, go) => { context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[AddressHeader].ToString() is { Length: > 0 } address ? address : "10.0.0.1"); return go(); });
            next(app);
        };
    }
}
