namespace Carcinus.Domain.Entities;

public sealed class BotArchetypeAssignment
{
    public Guid ArchetypeId { get; set; }
    public Guid BotId { get; set; }
    public string Archetype { get; set; } = string.Empty;
    public bool IsQuarantined { get; set; }
    public string? QuarantineReason { get; set; }
    public DateTime? QuarantinedUtc { get; set; }
    public DateTime AssignedUtc { get; set; }
}

public sealed class SiteVisit
{
    public Guid VisitId { get; set; }
    public Guid? BotId { get; set; }
    public string Path { get; set; } = string.Empty;
    public string? ReferrerDomain { get; set; }
    public bool IsCrawler { get; set; }
    public bool IsAsset { get; set; }
    public DateTime VisitedUtc { get; set; }
}

public sealed class BotLifecycleEvent
{
    public Guid EventId { get; set; }
    public Guid BotId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public int? QualityScore { get; set; }
    public DateTime CreatedUtc { get; set; }
}
