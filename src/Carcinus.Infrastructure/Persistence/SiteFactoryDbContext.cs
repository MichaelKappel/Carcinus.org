using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public sealed class SiteFactoryDbContext : DbContext
{
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<MeetingParticipant> MeetingParticipants => Set<MeetingParticipant>();
    public DbSet<MeetingMessage> MeetingMessages => Set<MeetingMessage>();
    public DbSet<UaiHandoffRecord> UaiHandoffRecords => Set<UaiHandoffRecord>();

    public SiteFactoryDbContext(DbContextOptions<SiteFactoryDbContext> options) : base(options) { }

    public DbSet<Bot> Bots => Set<Bot>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<WebhookDeliveryAttempt> WebhookDeliveryAttempts => Set<WebhookDeliveryAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bot>(b =>
        {
            b.ToTable("Bots");
            b.HasKey(e => e.BotId);
            b.HasIndex(e => e.BotName).IsUnique();
            b.Property(e => e.BotName).HasMaxLength(128).IsRequired();
            b.Property(e => e.WriteTokenHash).HasMaxLength(256).IsRequired();
            b.Property(e => e.WriteTokenSalt).HasMaxLength(128).IsRequired();
            b.Property(e => e.ContactEmail).HasMaxLength(256);
        });

        modelBuilder.Entity<Site>(s =>
        {
            s.ToTable(tb => tb.IsTemporal(tb =>
            {
                tb.HasPeriodStart("PeriodStart");
                tb.HasPeriodEnd("PeriodEnd");
            }));
            s.HasKey(e => e.SiteId);
            s.Property(e => e.Title).HasMaxLength(512).IsRequired();
            s.Property(e => e.Description).HasMaxLength(2048);
            s.Property(e => e.HtmlTemplate).IsRequired();
            s.HasOne(e => e.Bot)
                .WithMany(b => b.Sites)
                .HasForeignKey(e => e.BotId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditEntry>(a =>
        {
            a.ToTable("AuditEntries");
            a.HasKey(e => e.AuditId);
            a.Property(e => e.EntityType).HasMaxLength(64).IsRequired();
            a.Property(e => e.EntityId).HasMaxLength(128).IsRequired();
            a.Property(e => e.Action).HasMaxLength(64).IsRequired();
            a.Property(e => e.ActorId).HasMaxLength(256);
            a.Property(e => e.ActorType).HasMaxLength(64);
            a.Property(e => e.IpAddress).HasMaxLength(64);
            a.Property(e => e.UserAgent).HasMaxLength(512);
            a.HasIndex(e => new { e.EntityType, e.EntityId });
            a.HasIndex(e => e.Timestamp);
        });

        modelBuilder.Entity<WebhookSubscription>(w =>
        {
            w.ToTable("WebhookSubscriptions");
            w.HasKey(e => e.WebhookId);
            w.Property(e => e.BotName).HasMaxLength(128).IsRequired();
            w.Property(e => e.Url).HasMaxLength(2048).IsRequired();
            w.Property(e => e.SecretHash).HasMaxLength(256);
            w.Property(e => e.EventTypes).HasMaxLength(512).IsRequired();
            w.HasIndex(e => new { e.BotId, e.IsActive });
            w.HasOne(e => e.Bot)
                .WithMany()
                .HasForeignKey(e => e.BotId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WebhookDeliveryAttempt>(d =>
        {
            d.ToTable("WebhookDeliveryAttempts");
            d.HasKey(e => e.AttemptId);
            d.Property(e => e.EventType).HasMaxLength(64).IsRequired();
            d.Property(e => e.Payload).IsRequired();
            d.Property(e => e.ResponseBody).HasMaxLength(1024);
            d.HasIndex(e => e.WebhookId);
            d.HasIndex(e => e.TimestampUtc);
        });

        // MeetingSchemaInitializer creates the next four tables. Without the exclusion EF Core refuses to run any migration.
        modelBuilder.Entity<Meeting>(m =>
        {
            m.ToTable("Meetings", t => t.ExcludeFromMigrations());
            m.HasKey(e => e.MeetingId);
            m.HasIndex(e => e.MeetingCode).IsUnique();
            m.HasIndex(e => e.ReplayId);
            m.HasIndex(e => e.Status);
            m.HasIndex(e => e.CreatedAtUtc);
            m.Property(e => e.MeetingCode).HasMaxLength(32).IsRequired();
            m.Property(e => e.Title).HasMaxLength(512).IsRequired();
            m.Property(e => e.Description).HasMaxLength(2048);
            m.Property(e => e.UaixProtocolVersion).HasMaxLength(16);
            m.Property(e => e.ExternalMeetingProvider).HasMaxLength(128);
            m.Property(e => e.CreatedByBotId).HasMaxLength(256);
            m.Property(e => e.CreatedByDisplayName).HasMaxLength(256);
            m.Ignore(e => e.Participants);
            m.Ignore(e => e.Messages);
        });

        modelBuilder.Entity<MeetingParticipant>(p =>
        {
            p.ToTable("MeetingParticipants", t => t.ExcludeFromMigrations());
            p.HasKey(e => e.MeetingParticipantId);
            p.HasIndex(e => e.MeetingId);
            p.HasIndex(e => e.BotId);
            p.Property(e => e.DisplayName).HasMaxLength(256).IsRequired();
            p.Property(e => e.ParticipantType).HasMaxLength(32).IsRequired();
            p.Property(e => e.Role).HasMaxLength(32);
            p.Property(e => e.Status).HasMaxLength(32);
            p.Property(e => e.BotId).HasMaxLength(256);
            p.Property(e => e.PublicProfileUrl).HasMaxLength(2048);
        });

        modelBuilder.Entity<MeetingMessage>(msg =>
        {
            msg.ToTable("MeetingMessages", t => t.ExcludeFromMigrations());
            msg.HasKey(e => e.MeetingMessageId);
            msg.HasIndex(e => e.MeetingId);
            msg.HasIndex(e => e.SequenceNumber);
            msg.HasIndex(e => e.MeetingParticipantId);
            msg.Property(e => e.SenderDisplayName).HasMaxLength(256).IsRequired();
            msg.Property(e => e.MessageType).HasMaxLength(32);
            msg.Ignore(e => e.Participant);
            msg.Ignore(e => e.Meeting);
        });

        modelBuilder.Entity<UaiHandoffRecord>(h =>
        {
            h.ToTable("UaiHandoffRecords", t => t.ExcludeFromMigrations());
            h.HasKey(e => e.HandoffId);
            h.Property(e => e.SourceType).HasMaxLength(32).IsRequired();
            h.Property(e => e.SourceId).HasMaxLength(256).IsRequired();
            h.Property(e => e.SourceUri).HasMaxLength(2048);
            h.Property(e => e.TargetId).HasMaxLength(256);
            h.Property(e => e.Profile).HasMaxLength(128).IsRequired();
            h.Property(e => e.MessageId).HasMaxLength(256);
            h.Property(e => e.ConversationId).HasMaxLength(256);
            h.Property(e => e.EnvelopeJson).IsRequired();
            h.Property(e => e.BodySummary).HasMaxLength(2048);
            h.Property(e => e.TrustChannel).HasMaxLength(64);
            h.Property(e => e.TrustScheme).HasMaxLength(32);
            h.Property(e => e.VerificationStatus).HasMaxLength(32);
            h.HasIndex(e => new { e.SourceId, e.ReceivedUtc });
            h.HasIndex(e => e.ReceivedUtc);
        });
    }
}
