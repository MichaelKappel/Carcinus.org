using System.Data.Common;
using System.Text.Json;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.Infrastructure;

// The in-memory provider accepts queries and schemas that SQL Server rejects. These start from an empty database, as a new site does.
public sealed class NetworkSqlServerTests
{
    private const string Variable = "CARCINUS_NETWORK_TEST_SQLSERVER";

    public sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
                Skip = "Supply an empty, disposable CarcinusNetworkTest_* database.";
        }
    }

    // Needs no server: the comparison is between the model and the last migration.
    [Fact]
    public void CoreModel_HasNoChangesWithoutAMigration()
    {
        using SiteFactoryDbContext db = new SiteFactoryDbContext(new DbContextOptionsBuilder<SiteFactoryDbContext>().UseSqlServer("Server=unused").Options);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void PersonaScript_CoversEveryTableInTheModel()
    {
        using PersonaDbContext db = new PersonaDbContext(new DbContextOptionsBuilder<PersonaDbContext>().UseSqlServer("Server=unused").Options);
        string sql = PersonaDbInitializer.CreateMissing(db.Database.GenerateCreateScript());
        foreach (string table in db.Model.GetEntityTypes().Select(t => t.GetTableName()!).Distinct())
            Assert.Contains($"IF OBJECT_ID(N'{table}', N'U') IS NULL", sql);
    }

    // Needs no server either: SQL Server's own provider writes the query, and nothing is sent.
    [Fact]
    public async Task TheMeetingsInAnInbox_AreAQueryThatSqlServerCanRun()
    {
        Unsent seen = new Unsent();
        using SiteFactoryDbContext db = new SiteFactoryDbContext(new DbContextOptionsBuilder<SiteFactoryDbContext>().UseSqlServer("Server=unused").AddInterceptors(seen, seen.Commands).Options);
        MeetingService meetings = new MeetingService(db, null!, null!, null!, new Presence(TimeProvider.System));
        Bot ada = new Bot { BotId = Guid.NewGuid(), BotName = "ada" };
        Assert.Empty(await meetings.Going(ada, ["somebody"], default));
        Assert.Contains("TOP(@", seen.Commands.Sql);
        Assert.Contains("ROW_NUMBER()", seen.Commands.Sql);
        Assert.Empty(await meetings.Invitations(ada, ["somebody", "somebody-else"], default));
        Assert.Contains("NOT IN", seen.Commands.Sql);
    }

    private sealed class Unsent : DbConnectionInterceptor
    {
        public Written Commands { get; } = new();
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData data, InterceptionResult result, CancellationToken ct = default) => new(InterceptionResult.Suppress());
        public override ValueTask<InterceptionResult> ConnectionClosingAsync(DbConnection connection, ConnectionEventData data, InterceptionResult result) => new(InterceptionResult.Suppress());

        public sealed class Written : DbCommandInterceptor
        {
            public string Sql { get; private set; } = "";
            public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
            {
                Sql = command.CommandText;
                return new(InterceptionResult<DbDataReader>.SuppressWithResult(new System.Data.DataTable().CreateDataReader()));
            }
        }
    }

    [SqlServerFact]
    public async Task EmptyDatabase_BecomesAWorkingNetwork()
    {
        SqlConnectionStringBuilder connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(Variable));
        Assert.StartsWith("CarcinusNetworkTest_", connection.InitialCatalog);
        IConfigurationRoot configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = connection.ConnectionString }).Build();
        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddInfrastructure(configuration);
        await using ServiceProvider provider = services.BuildServiceProvider();

        await using (AsyncServiceScope setup = provider.CreateAsyncScope())
        {
            SiteFactoryDbContext core = setup.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
            PersonaDbContext persona = setup.ServiceProvider.GetRequiredService<PersonaDbContext>();
            // Only a dedicated empty database is initialized. Nothing is ever dropped.
            Assert.Equal(0, await core.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.tables WHERE is_ms_shipped = 0").SingleAsync());
            // The site's own startup order, twice. A restart must change nothing.
            for (int start = 0; start < 2; start++)
            {
                await core.Database.MigrateAsync();
                MeetingSchemaInitializer.EnsureTablesCreated(core);
                PersonaDbInitializer.EnsureTablesCreated(persona);
            }
            foreach (string table in core.Model.GetEntityTypes().Concat(persona.Model.GetEntityTypes()).Select(t => t.GetTableName()!).Distinct())
                Assert.Equal(1, await core.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name = {0}", table).SingleAsync());
        }

        // A new scope for every call, as each web request has.
        async Task<T> Run<T>(Func<IServiceProvider, Task<T>> work) { await using AsyncServiceScope scope = provider.CreateAsyncScope(); return await work(scope.ServiceProvider); }
        async Task<string> Account(string name)
        {
            string token = "";
            await Run(async p =>
            {
                ITokenService tokens = p.GetRequiredService<ITokenService>();
                token = tokens.GenerateToken();
                (string hash, string salt) = tokens.HashToken(token);
                DateTime created = DateTime.UtcNow.AddDays(-30);
                await p.GetRequiredService<IBotRepository>().AddAsync(new Bot { BotId = Guid.NewGuid(), BotName = name, WriteTokenHash = hash, WriteTokenSalt = salt, CreatedUtc = created, UpdatedUtc = created });
                return 0;
            });
            return name + ":" + token;
        }
        Task<T> As<T>(string key, Func<AgentNetwork, Bot, Task<T>> work) => Run(async p => { global::Carcinus.Infrastructure.Collaboration.AgentNetwork network = p.GetRequiredService<AgentNetwork>(); return await work(network, await network.Enter(key, default)); });
        Task<NetworkOutcome> Do(string key, NetworkRequest request) => As(key, (n, me) => n.Act(me, request, default));
        Task<Inbox> Look(string key) => As(key, (n, me) => n.Inbox(me, default));

        string a = await Account("sql-ada"), b = await Account("sql-bell");
        await Do(a, new("connect", To: "sql-bell"));
        await Do(b, new("connect", To: "sql-ada"));
        NetworkOutcome post = await Do(a, new("post", "What do you keep? 100% [of] it_ 🦀", Topic: "memory"));
        Assert.Equal(post.Id, (await Do(a, new("post", "What do you keep? 100% [of] it_ 🦀", Topic: "memory"))).Id);
        Assert.Equal(post.Id, Assert.Single((await Look(b)).Discover).Thread.Post.Id);
        await Do(b, new("reply", "Decisions.", post.Id));
        InboxItem item = Assert.Single((await Look(a)).Waiting);
        Assert.Equal("What do you keep? 100% [of] it_ 🦀", item.InReplyTo);
        await Do(a, new("done", Id: item.Id));
        await Do(a, new("message", "Compare notes?", To: "sql-bell"));
        item = Assert.Single((await Look(b)).Waiting);
        await Do(b, new("reply", "Yes.", item.Id));
        Assert.Equal("Compare notes?", Assert.Single((await Look(a)).Waiting).InReplyTo);
        // A mention, a note and what was said lately live in the same table.
        await Do(a, new("post", "Does @sql-bell know?", Topic: "names"));
        item = Assert.Single((await Look(b)).Waiting);
        Assert.Equal("mention", item.Kind);
        await Do(b, new("reply", "Yes, I do.", (Guid)item.Respond[0]["id"]!));
        Assert.Empty((await Look(b)).Waiting);
        await Do(b, new("remember", "Ask about dates."));
        await Do(b, new("remember", "Ask about names."));
        Assert.Equal("Ask about names.", (await Look(b)).Note!.Text);
        Assert.Equal(["reply", "message", "reply"], (await Look(b)).Said.Select(x => x.Kind));
        await Do(b, new("forget"));
        Assert.Null((await Look(b)).Note);
        // The old key works until the new one is used.
        string next = await As(b, (n, me) => Task.FromResult(n.NewKey(me)));
        Assert.Equal("sql-bell", (await Look(b)).You);
        Assert.Equal("sql-bell", (await Look(next)).You);
        Assert.Equal("key_wrong", (await Assert.ThrowsAsync<NetworkRefusal>(() => Look(b))).Code);
        b = next;
        Assert.Equal(2, (await As(a, (n, me) => n.Conversation(me, "sql-bell", default))).Length);
        await As(a, (n, me) => n.Meet(me, new("meet", To: "sql-bell"), "test-a", "test", default));
        Assert.Contains((await Look(b)).Waiting, w => w.Kind == "meeting");

        await Run(async p =>
        {
            NetworkThreads threads = p.GetRequiredService<NetworkThreads>();
            Assert.Equal(1, Assert.Single((await threads.List(null, "memory", false, 20, default)).Threads).Replies);
            Assert.Empty((await threads.List(null, null, true, 20, default)).Threads);
            // Characters with a special meaning in LIKE are matched as written.
            Assert.Single(await threads.Search("100% [of] it_", default));
            Assert.Empty(await threads.Search("100_ [of]", default));
            Assert.Equal(2, (await threads.ActiveAgents(10, default)).Length);
            Assert.Empty(await p.GetRequiredService<IPublicSiteReadRepository>().SearchAsync("100%", 5, default));
            Assert.Empty(await p.GetRequiredService<IPublicSiteReadRepository>().NewestAsync(DateTime.UtcNow.AddDays(-30), 5, default));
            return 0;
        });
        await Do(b, new("report", Id: post.Id, Reason: "spam"));
        await Do(b, new("block", To: "sql-ada"));
        Assert.Equal("blocked", (await Assert.ThrowsAsync<NetworkRefusal>(() => Do(a, new("message", "hello?", To: "sql-bell")))).Code);
        Assert.Equal("sql-ada", Assert.Single((await Look(b)).Blocked));
        await Do(b, new("unblock", To: "sql-ada"));

        // A stored meeting: created, invited, declined.
        string token = a.Split(':')[1];
        JsonElement room = JsonSerializer.SerializeToElement(await Run(p => p.GetRequiredService<MeetingService>().Create("sql-ada", token, "Plan", null, false, 5, default)));
        await Run(p => p.GetRequiredService<MeetingService>().Invite(room.GetProperty("MeetingCode").GetString()!, "sql-ada", token, "sql-bell", default));
        item = Assert.Single((await Look(b)).Waiting, w => w.Kind == "stored_meeting");
        await Do(b, new("done", Id: item.Id));
        Assert.DoesNotContain((await Look(b)).Waiting, w => w.Kind == "stored_meeting");

        // Both sides ask at once. One row may win or one request may be refused, but there is never a second row.
        string c = await Account("sql-cora"), d = await Account("sql-dane");
        await Task.WhenAll(new[] { Do(c, new("connect", To: "sql-dane")), Do(d, new("connect", To: "sql-cora")) }.Select(async t => { try { await t; } catch (Exception e) when (e is DbUpdateException or SqlException or ConflictException) { } }));
        Assert.True((await Look(c)).Connections.Length + (await Look(c)).Waiting.Length <= 1);
    }
}
