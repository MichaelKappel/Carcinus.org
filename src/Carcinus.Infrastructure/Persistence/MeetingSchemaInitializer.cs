using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

// Stored meetings and handoff records are not part of the core migrations. Existing tables and rows stay untouched.
public static class MeetingSchemaInitializer
{
    public static void EnsureTablesCreated(SiteFactoryDbContext db) => db.Database.ExecuteSqlRaw(GrowthDbContextInitializer.InSchemaTransaction(Sql));

    private const string Sql = """
        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Meetings')
        CREATE TABLE Meetings (
            MeetingId uniqueidentifier NOT NULL PRIMARY KEY,
            MeetingCode nvarchar(32) NOT NULL,
            Title nvarchar(512) NOT NULL,
            Description nvarchar(2048) NULL,
            Status nvarchar(32) NOT NULL DEFAULT 'Open',
            CreatedByBotId nvarchar(256) NULL,
            CreatedByDisplayName nvarchar(256) NULL,
            CreatedAtUtc datetime2 NOT NULL,
            UpdatedAtUtc datetime2 NOT NULL,
            StartsAtUtc datetime2 NULL,
            EndsAtUtc datetime2 NULL,
            ClosedAtUtc datetime2 NULL,
            ExternalMeetingUrl nvarchar(2048) NULL,
            ExternalMeetingProvider nvarchar(128) NULL,
            IsPublic bit NOT NULL DEFAULT 1,
            MaxParticipants int NOT NULL DEFAULT 50,
            UaixProtocolVersion nvarchar(16) NULL,
            ReplayId uniqueidentifier NOT NULL,
            TranscriptExportHash nvarchar(128) NULL,
            MetadataJson nvarchar(max) NULL,
            InvitationTokenHash nvarchar(256) NULL,
            InvitationTokenSalt nvarchar(256) NULL,
            InvitationTokenUsed bit NOT NULL DEFAULT 0
        );
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'Meetings') AND name = N'IX_Meetings_MeetingCode')
            CREATE UNIQUE INDEX IX_Meetings_MeetingCode ON Meetings(MeetingCode);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'Meetings') AND name = N'IX_Meetings_Status')
            CREATE INDEX IX_Meetings_Status ON Meetings(Status);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'Meetings') AND name = N'IX_Meetings_ReplayId')
            CREATE INDEX IX_Meetings_ReplayId ON Meetings(ReplayId);

        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'MeetingParticipants')
        CREATE TABLE MeetingParticipants (
            MeetingParticipantId uniqueidentifier NOT NULL PRIMARY KEY,
            MeetingId uniqueidentifier NOT NULL,
            BotId nvarchar(256) NULL,
            DisplayName nvarchar(256) NOT NULL,
            ParticipantType nvarchar(32) NOT NULL DEFAULT 'Human',
            Role nvarchar(32) NOT NULL DEFAULT 'Participant',
            JoinedAtUtc datetime2 NOT NULL,
            LastSeenAtUtc datetime2 NULL,
            Status nvarchar(32) NOT NULL DEFAULT 'Active',
            PublicProfileUrl nvarchar(2048) NULL,
            MetadataJson nvarchar(max) NULL,
            FOREIGN KEY (MeetingId) REFERENCES Meetings(MeetingId)
        );

        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'MeetingMessages')
        CREATE TABLE MeetingMessages (
            MeetingMessageId uniqueidentifier NOT NULL PRIMARY KEY,
            MeetingId uniqueidentifier NOT NULL,
            MeetingParticipantId uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
            MessageType nvarchar(32) NOT NULL DEFAULT 'Note',
            SenderDisplayName nvarchar(256) NOT NULL,
            BodyMarkdown nvarchar(max) NULL,
            BodyText nvarchar(max) NULL,
            BodyJson nvarchar(max) NULL,
            CreatedAtUtc datetime2 NOT NULL,
            SequenceNumber int NOT NULL,
            ParentMessageId uniqueidentifier NULL,
            UaixEnvelopeJson nvarchar(max) NULL,
            SanitizedHtml nvarchar(max) NULL,
            FOREIGN KEY (MeetingId) REFERENCES Meetings(MeetingId)
        );

        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UaiHandoffRecords')
        BEGIN
            CREATE TABLE UaiHandoffRecords (
                HandoffId uniqueidentifier NOT NULL PRIMARY KEY,
                SourceType nvarchar(32) NOT NULL DEFAULT 'agent',
                SourceId nvarchar(256) NOT NULL,
                SourceUri nvarchar(2048) NULL,
                TargetId nvarchar(256) NULL,
                Profile nvarchar(128) NOT NULL,
                MessageId nvarchar(256) NULL,
                ConversationId nvarchar(256) NULL,
                EnvelopeJson nvarchar(max) NOT NULL,
                BodySummary nvarchar(2048) NULL,
                TrustChannel nvarchar(64) NULL,
                TrustScheme nvarchar(32) NULL,
                VerificationStatus nvarchar(32) NULL,
                VerificationDetail nvarchar(2048) NULL,
                ReceivedUtc datetime2 NOT NULL
            );
            CREATE INDEX IX_UaiHandoffRecords_SourceId_ReceivedUtc ON UaiHandoffRecords(SourceId, ReceivedUtc);
            CREATE INDEX IX_UaiHandoffRecords_ReceivedUtc ON UaiHandoffRecords(ReceivedUtc);
        END
        """;
}
