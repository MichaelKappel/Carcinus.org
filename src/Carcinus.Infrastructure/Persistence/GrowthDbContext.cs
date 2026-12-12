using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public sealed class GrowthDbContext : DbContext
{
    public GrowthDbContext(DbContextOptions<GrowthDbContext> options) : base(options) { }

    public DbSet<SiteVisit> SiteVisits => Set<SiteVisit>();
    public DbSet<BotLifecycleEvent> BotLifecycleEvents => Set<BotLifecycleEvent>();
    public DbSet<BotArchetypeAssignment> BotArchetypeAssignments => Set<BotArchetypeAssignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SiteVisit>(v =>
        {
            v.ToTable("SiteVisits");
            v.HasKey(e => e.VisitId);
            v.Property(e => e.Path).HasMaxLength(512).IsRequired();
            v.Property(e => e.ReferrerDomain).HasMaxLength(256);
            v.HasIndex(e => e.BotId);
            v.HasIndex(e => e.VisitedUtc);
        });

        modelBuilder.Entity<BotLifecycleEvent>(e =>
        {
            e.ToTable("BotLifecycleEvents");
            e.HasKey(x => x.EventId);
            e.Property(x => x.EventType).HasMaxLength(64).IsRequired();
            e.Property(x => x.Summary).HasMaxLength(512);
            e.HasIndex(x => x.BotId);
            e.HasIndex(x => x.CreatedUtc);
        });

        modelBuilder.Entity<BotArchetypeAssignment>(a =>
        {
            a.ToTable("BotArchetypeAssignments");
            a.HasKey(x => x.ArchetypeId);
            a.Property(x => x.Archetype).HasMaxLength(64).IsRequired();
            a.Property(x => x.QuarantineReason).HasMaxLength(256);
            a.HasIndex(x => x.BotId).IsUnique();
        });
    }
}
