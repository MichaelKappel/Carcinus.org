using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public static class GrowthDbContextInitializer
{
    // Shared transaction body for startup repair and the first tracked schema revision.
    // Existing tables and rows are never dropped or rewritten.
    internal const string SiteVisitsSchemaSql = @"
        IF OBJECT_ID(N'SiteVisits', N'U') IS NULL
        BEGIN
            CREATE TABLE [SiteVisits] (
                [VisitId] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
                [BotId] UNIQUEIDENTIFIER NULL,
                [Path] NVARCHAR(512) NOT NULL,
                [ReferrerDomain] NVARCHAR(256) NULL,
                [IsCrawler] BIT NOT NULL DEFAULT 0,
                [IsAsset] BIT NOT NULL DEFAULT 0,
                [VisitedUtc] DATETIME2 NOT NULL
            );
        END;
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'SiteVisits') AND name = N'IX_SiteVisits_BotId')
            CREATE INDEX [IX_SiteVisits_BotId] ON [SiteVisits] ([BotId]);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'SiteVisits') AND name = N'IX_SiteVisits_VisitedUtc')
            CREATE INDEX [IX_SiteVisits_VisitedUtc] ON [SiteVisits] ([VisitedUtc]);";

    // Serialize concurrent schema repair across IIS workers and keep DDL transactional.
    internal static string InSchemaTransaction(string statements) => @"
        BEGIN TRY
            BEGIN TRANSACTION;
            DECLARE @lockResult int;
            EXEC @lockResult = sys.sp_getapplock @Resource = N'Carcinus.SchemaUpdate',
                @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 5000;
            IF @lockResult < 0 THROW 51000, 'Carcinus schema update lock unavailable.', 1;
            EXEC sys.sp_executesql N'" + statements.Replace("'", "''") + @"';
            COMMIT TRANSACTION;
        END TRY
        BEGIN CATCH
            IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
            THROW;
        END CATCH;";

    private static readonly string SiteVisitsSql = InSchemaTransaction(SiteVisitsSchemaSql);

    /// <summary>Creates the page-hit table and missing indexes without modifying existing rows.</summary>
    public static Task<int> EnsureSiteVisitsCreatedAsync(GrowthDbContext db, CancellationToken cancellationToken = default)
        => db.Database.ExecuteSqlRawAsync(SiteVisitsSql, cancellationToken);

    public static void EnsureTablesCreated(GrowthDbContext db)
    {
        db.Database.ExecuteSqlRaw(SiteVisitsSql);
        db.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'BotLifecycleEvents')
            BEGIN
                CREATE TABLE [BotLifecycleEvents] (
                    [EventId] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
                    [BotId] UNIQUEIDENTIFIER NOT NULL,
                    [EventType] NVARCHAR(64) NOT NULL,
                    [Summary] NVARCHAR(512) NULL,
                    [QualityScore] INT NULL,
                    [CreatedUtc] DATETIME2 NOT NULL
                );
                CREATE INDEX [IX_BotLifecycleEvents_BotId] ON [BotLifecycleEvents] ([BotId]);
                CREATE INDEX [IX_BotLifecycleEvents_CreatedUtc] ON [BotLifecycleEvents] ([CreatedUtc]);
            END;

            IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'BotArchetypeAssignments')
            BEGIN
                CREATE TABLE [BotArchetypeAssignments] (
                    [ArchetypeId] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
                    [BotId] UNIQUEIDENTIFIER NOT NULL,
                    [Archetype] NVARCHAR(64) NOT NULL,
                    [IsQuarantined] BIT NOT NULL DEFAULT 0,
                    [QuarantineReason] NVARCHAR(256) NULL,
                    [QuarantinedUtc] DATETIME2 NULL,
                    [AssignedUtc] DATETIME2 NOT NULL
                );
                CREATE UNIQUE INDEX [IX_BotArchetypeAssignments_BotId] ON [BotArchetypeAssignments] ([BotId]);
            END;
        ");
    }
}
