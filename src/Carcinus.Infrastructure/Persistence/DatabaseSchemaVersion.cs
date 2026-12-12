using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

/// <summary>Versions tracked Carcinus schema updates, starting with the SiteVisits repair.
/// This is independent of the application release and the existing EF migration history.</summary>
public static class DatabaseSchemaVersion
{
    public const string CurrentVersion = "1.0.0";

    private const string ReadSql = """
        SELECT COALESCE((SELECT TOP (1) [SchemaVersion]
            FROM [dbo].[CarcinusSchemaVersions] ORDER BY [Revision] DESC), N'') AS [Value]
        """;

    internal static async Task<string?> ReadAppliedAsync(GrowthDbContext db, CancellationToken cancellationToken = default)
    {
        try
        {
            string value = await db.Database.SqlQueryRaw<string>(ReadSql).SingleAsync(cancellationToken);
            return value.Length == 0 ? null : value;
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return null; // Legacy database: no version ledger yet.
        }
    }

    // Called after successful statistics queries. Healthy refreshes only read the persisted version.
    public static async Task<string> ReadOrApplyAsync(GrowthDbContext db, CancellationToken cancellationToken = default)
    {
        string? applied = await ReadAppliedAsync(db, cancellationToken);
        if (applied is not null)
            return applied; // Never downgrade a database or rewrite an already recorded revision.

        // Revision 1 is immutable. Future schema changes must add ordered revisions, not edit this receipt.
        // All required DDL and the version record commit together. The column probe also rejects incomplete legacy tables.
        string sql = GrowthDbContextInitializer.InSchemaTransaction(
            GrowthDbContextInitializer.SiteVisitsSchemaSql + """

            EXEC sys.sp_executesql N'SELECT TOP (0) [VisitId], [BotId], [Path], [ReferrerDomain],
                [IsCrawler], [IsAsset], [VisitedUtc] FROM [SiteVisits]';
            IF OBJECT_ID(N'dbo.CarcinusSchemaVersions', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[CarcinusSchemaVersions] (
                    [Revision] int NOT NULL PRIMARY KEY,
                    [SchemaVersion] nvarchar(32) NOT NULL,
                    [AppliedUtc] datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
                );
            END;
            EXEC sys.sp_executesql N'
                IF NOT EXISTS (SELECT 1 FROM [dbo].[CarcinusSchemaVersions])
                    INSERT INTO [dbo].[CarcinusSchemaVersions] ([Revision], [SchemaVersion]) VALUES (1, N''1.0.0'');';
            """);
        await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
        return await ReadAppliedAsync(db, cancellationToken)
            ?? throw new InvalidOperationException("Database schema update was not recorded.");
    }
}
