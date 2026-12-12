using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public static class GrowthDbContextInitializer
{
    public static void EnsureTablesCreated(GrowthDbContext db)
    {
        db.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'SiteVisits')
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
                CREATE INDEX [IX_SiteVisits_BotId] ON [SiteVisits] ([BotId]);
                CREATE INDEX [IX_SiteVisits_VisitedUtc] ON [SiteVisits] ([VisitedUtc]);
            END;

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
