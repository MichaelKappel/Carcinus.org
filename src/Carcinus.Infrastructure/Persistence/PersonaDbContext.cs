using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public sealed class PersonaDbContext : DbContext
{
    public PersonaDbContext(DbContextOptions<PersonaDbContext> options) : base(options) { }

    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<CharacterBookEntry> CharacterBookEntries => Set<CharacterBookEntry>();
    public DbSet<KnowledgeBase> KnowledgeBases => Set<KnowledgeBase>();
    public DbSet<KnowledgeDocument> KnowledgeDocuments => Set<KnowledgeDocument>();
    public DbSet<KnowledgeChunk> KnowledgeChunks => Set<KnowledgeChunk>();
    public DbSet<KnowledgeTag> KnowledgeTags => Set<KnowledgeTag>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<MemoryRecord> MemoryRecords => Set<MemoryRecord>();
    public DbSet<AgentRelationship> AgentRelationships => Set<AgentRelationship>();
    public DbSet<AgentMessage> AgentMessages => Set<AgentMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Persona>(p =>
        {
            p.ToTable("Personas");
            p.HasKey(e => e.PersonaId);
            p.HasIndex(e => e.Slug).IsUnique();
            p.HasIndex(e => e.BotId);
            p.Property(e => e.Slug).HasMaxLength(128).IsRequired();
            p.Property(e => e.DisplayName).HasMaxLength(256).IsRequired();
            p.Property(e => e.RoleTitle).HasMaxLength(256);
            p.Property(e => e.ShortDescription).HasMaxLength(512);
            p.Property(e => e.AvatarUrl).HasMaxLength(2048);
        });

        modelBuilder.Entity<CharacterBookEntry>(c =>
        {
            c.ToTable("CharacterBookEntries");
            c.HasKey(e => e.EntryId);
            c.Property(e => e.Keys).HasMaxLength(1024).IsRequired();
            c.Property(e => e.Content).IsRequired();
            c.HasIndex(e => e.PersonaId);
        });

        modelBuilder.Entity<KnowledgeBase>(k =>
        {
            k.ToTable("KnowledgeBases");
            k.HasKey(e => e.KnowledgeBaseId);
            k.HasIndex(e => e.PersonaId).IsUnique();
            k.Property(e => e.Title).HasMaxLength(256).IsRequired();
            k.Property(e => e.Description).HasMaxLength(1024);
        });

        modelBuilder.Entity<KnowledgeDocument>(d =>
        {
            d.ToTable("KnowledgeDocuments");
            d.HasKey(e => e.DocumentId);
            d.HasIndex(e => e.KnowledgeBaseId);
            d.Property(e => e.Title).HasMaxLength(512).IsRequired();
            d.Property(e => e.SourceType).HasMaxLength(64).IsRequired();
            d.Property(e => e.SourceUrl).HasMaxLength(2048);
            d.Property(e => e.OriginalFileName).HasMaxLength(512);
            d.Property(e => e.ContentHash).HasMaxLength(128);
            d.HasOne(e => e.KnowledgeBase).WithMany(k => k.Documents).HasForeignKey(e => e.KnowledgeBaseId).OnDelete(DeleteBehavior.Cascade);
            d.HasMany(e => e.Tags).WithOne(t => t.Document).HasForeignKey(t => t.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<KnowledgeChunk>(c =>
        {
            c.ToTable("KnowledgeChunks");
            c.HasKey(e => e.ChunkId);
            c.HasIndex(e => e.DocumentId);
            c.Property(e => e.ChunkText).IsRequired();
            c.HasOne(e => e.Document).WithMany(d => d.Chunks).HasForeignKey(e => e.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<KnowledgeTag>(t =>
        {
            t.ToTable("KnowledgeTags");
            t.HasKey(e => e.TagId);
            t.HasIndex(e => e.DocumentId);
            t.Property(e => e.Tag).HasMaxLength(128).IsRequired();
            t.HasOne(e => e.Document).WithMany(d => d.Tags).HasForeignKey(e => e.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContactMessage>(c =>
        {
            c.ToTable("ContactMessages");
            c.HasKey(e => e.MessageId);
            c.Property(e => e.Subject).HasMaxLength(512);
            c.Property(e => e.Body).IsRequired();
        });

        modelBuilder.Entity<MemoryRecord>(m =>
        {
            m.ToTable("MemoryRecords");
            m.HasKey(e => e.MemoryId);
            m.HasIndex(e => e.MemoryType);
            m.HasIndex(e => e.IsApproved);
            m.Property(e => e.Title).HasMaxLength(512).IsRequired();
            m.Property(e => e.Content).IsRequired();
            m.Property(e => e.MemoryType).HasMaxLength(64).IsRequired();
            m.Property(e => e.Checksum).HasMaxLength(128);
            m.Property(e => e.Source).HasMaxLength(256);
            m.Property(e => e.Summary).HasMaxLength(2048);
        });

        modelBuilder.Entity<AgentRelationship>(r =>
        {
            r.ToTable("AgentRelationships");
            r.HasKey(e => e.RelationshipId);
            r.HasIndex(e => e.AgentId);
            r.HasIndex(e => e.RelatedAgentId);
            r.Property(e => e.AgentId).HasMaxLength(128).IsRequired();
            r.Property(e => e.RelatedAgentId).HasMaxLength(128).IsRequired();
        });

        modelBuilder.Entity<AgentMessage>(a =>
        {
            a.ToTable("AgentMessages");
            a.HasKey(e => e.MessageId);
            a.HasIndex(e => e.ToAgentId);
            a.HasIndex(e => e.FromAgentId);
            a.HasIndex(e => e.ConversationId);
            a.HasIndex(e => new { e.MessageType, e.CreatedUtc });
            a.Property(e => e.ToAgentId).HasMaxLength(128).IsRequired();
            a.Property(e => e.FromAgentId).HasMaxLength(128).IsRequired();
            a.Property(e => e.Subject).HasMaxLength(512);
            a.Property(e => e.Body).IsRequired();
            a.Property(e => e.MessageType).HasMaxLength(64);
        });
    }
}
