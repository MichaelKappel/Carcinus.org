using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class SiteVisitsSchemaTests
{
    // Opt in with an existing disposable SQL Server database named CarcinusFooterTest_*.
    public sealed class SqlServerSchemaFactAttribute : FactAttribute
    {
        public SqlServerSchemaFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CARCINUS_TEST_SQLSERVER")))
                Skip = "Set CARCINUS_TEST_SQLSERVER to an isolated, disposable SQL Server database.";
        }
    }

    [SqlServerSchemaFact]
    public async Task MissingTableIsCreatedAndRepeatedInitializationPreservesRows()
    {
        SqlConnectionStringBuilder connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("CARCINUS_TEST_SQLSERVER"));
        Assert.StartsWith("CarcinusFooterTest_", connection.InitialCatalog);
        DbContextOptions<GrowthDbContext> options = new DbContextOptionsBuilder<GrowthDbContext>().UseSqlServer(connection.ConnectionString).Options;
        await using GrowthDbContext db = new GrowthDbContext(options);
        // Use a fresh disposable database to exercise the missing-table branch.
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
            "SELECT CASE WHEN OBJECT_ID(N'SiteVisits', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync());
        Assert.Null(await DatabaseSchemaVersion.ReadAppliedAsync(db));
        // A broken pre-existing table must not be stamped as upgraded.
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE [SiteVisits] ([VisitId] uniqueidentifier NOT NULL PRIMARY KEY)");
        await Assert.ThrowsAsync<SqlException>(() => DatabaseSchemaVersion.ReadOrApplyAsync(db));
        Assert.Null(await DatabaseSchemaVersion.ReadAppliedAsync(db));
        // Remove only the malformed fixture we created in this disposable database.
        await db.Database.ExecuteSqlRawAsync("DROP TABLE [SiteVisits]");
        Assert.Equal("1.0.0", await DatabaseSchemaVersion.ReadOrApplyAsync(db));
        Assert.Equal("1.0.0", await DatabaseSchemaVersion.ReadAppliedAsync(db));
        DateTime appliedUtc = await db.Database.SqlQueryRaw<DateTime>(
            "SELECT [AppliedUtc] AS [Value] FROM [dbo].[CarcinusSchemaVersions] WHERE [Revision] = 1").SingleAsync();
        SiteVisit visit = new SiteVisit { VisitId = Guid.NewGuid(), Path = "/schema-test", VisitedUtc = DateTime.UtcNow };
        db.SiteVisits.Add(visit);
        await db.SaveChangesAsync();
        await GrowthDbContextInitializer.EnsureSiteVisitsCreatedAsync(db);
        Assert.True(await db.SiteVisits.AsNoTracking().AnyAsync(row => row.VisitId == visit.VisitId));
        Assert.Equal("1.0.0", await DatabaseSchemaVersion.ReadOrApplyAsync(db));
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM [dbo].[CarcinusSchemaVersions]").SingleAsync());
        Assert.Equal(appliedUtc, await db.Database.SqlQueryRaw<DateTime>(
            "SELECT [AppliedUtc] AS [Value] FROM [dbo].[CarcinusSchemaVersions] WHERE [Revision] = 1").SingleAsync());
        // A previous application release must never overwrite a newer applied revision.
        await db.Database.ExecuteSqlRawAsync("INSERT INTO [dbo].[CarcinusSchemaVersions] ([Revision], [SchemaVersion]) VALUES (2, N'2.0.0')");
        Assert.Equal("2.0.0", await DatabaseSchemaVersion.ReadOrApplyAsync(db));
        db.SiteVisits.Remove(visit);
        await db.SaveChangesAsync();
    }

    [Fact]
    public void NonSqlErrorDoesNotInventSqlErrorNumber()
    {
        Assert.Null(DatabaseFailureDetails.GetSqlErrorNumber(new InvalidOperationException("outer", new Exception("inner"))));
    }
}
