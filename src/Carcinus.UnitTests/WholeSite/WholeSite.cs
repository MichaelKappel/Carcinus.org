using System.Data.Common;
using System.Net;
using System.Text;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using Carcinus.Web.Controllers;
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

// The site's own Program with its whole pipeline, as deployed. Only the database engine is replaced: one relational
// database in memory, so that queries are really translated and run. It says nothing about SQL Server's own behavior.
public sealed class WholeSite : WebApplicationFactory<HomeController>
{
    private readonly SqliteConnection kept = Open();

    internal const string ServerKey = "ensk_only_for_this_test", BrowserKey = "enpk_only_for_this_test";

    /// <summary>What the monitoring service would receive. Null leaves monitoring off, as in most tests.</summary>
    internal MonitoringService? Monitoring { get; init; }

    /// <summary>Where the site writes down what goes wrong. Empty leaves no files behind.</summary>
    internal string LogFolder { get; init; } = "";

    /// <summary>Does something to the database behind the back of the site, such as breaking it.</summary>
    internal void Database(string sql)
    {
        using SqliteCommand command = kept.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>All that is stored, as text. Left out is what the site notes about every request: that it came, and which page was opened.</summary>
    internal string Stored()
    {
        using SqliteCommand tables = kept.CreateCommand();
        tables.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditEntries', 'SiteVisits') ORDER BY name";
        List<string> names = new List<string>();
        using (SqliteDataReader reader = tables.ExecuteReader()) while (reader.Read()) names.Add(reader.GetString(0));
        StringBuilder all = new StringBuilder();
        foreach (string name in names)
        {
            using SqliteCommand rows = kept.CreateCommand();
            rows.CommandText = $"SELECT * FROM \"{name}\" ORDER BY rowid";
            using SqliteDataReader reader = rows.ExecuteReader();
            while (reader.Read()) all.Append(name).Append(": ").AppendJoin(" | ", Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetName(i) + "=" + (reader.IsDBNull(i) ? "" : reader.GetValue(i) is byte[] bytes ? Convert.ToHexString(bytes) : reader.GetValue(i)))).Append('\n');
        }
        return all.ToString();
    }

    private static SqliteConnection Open()
    {
        SqliteConnection connection = new SqliteConnection($"Data Source=site-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        connection.Open();
        return connection;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        // In production nobody checks this. Here a part that nobody registered, or that lives longer than what it holds, stops the start.
        builder.UseDefaultServiceProvider(options => options.ValidateOnBuild = options.ValidateScopes = true);
        builder.UseSetting("Web:BaseUrl", "https://carcinus.org");
        builder.UseSetting("Web:LogFolder", LogFolder);
        if (Monitoring == null)
        {
            builder.UseSetting("Serilog:MinimumLevel:Default", "Fatal");
            builder.UseSetting("ErrorNotifier:Enabled", "false");
            builder.ConfigureLogging(logging => logging.ClearProviders());
        }
        else
        {
            builder.UseSetting("ErrorNotifier:ApiKey", ServerKey);
            builder.UseSetting("ErrorNotifier:BrowserProjectKey", BrowserKey);
            builder.UseSetting("ErrorNotifier:FlushInterval", "00:00:00.2");
            builder.ConfigureServices(services => services.AddHttpClient("ErrorNotifier.Extensions.Logging").ConfigurePrimaryHttpMessageHandler(() => Monitoring));
        }
        builder.ConfigureServices(services =>
        {
            Swap<SiteFactoryDbContext>(services);
            Swap<PersonaDbContext>(services);
            Swap<GrowthDbContext>(services);
            // A test never calls the live site, whose address it bears. And it says itself when visits are stored.
            foreach (ServiceDescriptor job in services.Where(d => d.ImplementationType == typeof(StayAwake) || d.ServiceType == typeof(IHostedService) && d.ImplementationFactory?.Method.ReturnType == typeof(FooterStatisticsService)).ToArray()) services.Remove(job);
            services.AddSingleton<IStartupFilter, CallerAddress>();
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        IHost host = builder.Build();
        using (IServiceScope scope = host.Services.CreateScope())
            foreach (DbContext db in new DbContext[] { scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>(), scope.ServiceProvider.GetRequiredService<PersonaDbContext>(), scope.ServiceProvider.GetRequiredService<GrowthDbContext>() })
                foreach (string sql in db.Database.GenerateCreateScript().Split(";\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(s => s.Length > 1))
                    try { using SqliteCommand command = kept.CreateCommand(); command.CommandText = sql; command.ExecuteNonQuery(); }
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
        foreach (ServiceDescriptor d in services.Where(d => d.ServiceType == typeof(T) || d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(T))).ToArray()) services.Remove(d);
        services.AddDbContext<T>(options => options.UseSqlite(kept.ConnectionString).AddInterceptors(new ExactText(), AlsoForSqlServer<T>.Same, Asked).ReplaceService<IModelCustomizer, ForSqlite>());
    }

    /// <summary>Counts what is asked of the database of this site. Other tests run their own sites at the same time.</summary>
    internal sealed class Counter : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        private int commands;
        public int Commands => Volatile.Read(ref commands);
        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData data, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            Interlocked.Increment(ref commands);
            return new(result);
        }
    }

    internal Counter Asked { get; } = new();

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
            foreach (IMutableEntityType entity in model.Model.GetEntityTypes())
            {
                entity.SetIsTableExcludedFromMigrations(false);
                foreach (IMutableProperty property in entity.GetProperties())
                {
                    property.SetDefaultValueSql(property.Name is "PeriodStart" or "PeriodEnd" ? "'0001-01-01 00:00:00'" : null);
                    property.SetComputedColumnSql(null);
                    property.SetColumnType(null);
                    if (property.IsConcurrencyToken && property.ClrType == typeof(byte[])) { property.IsConcurrencyToken = false; property.IsNullable = true; property.ValueGenerated = ValueGenerated.Never; }
                }
            }
        }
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
