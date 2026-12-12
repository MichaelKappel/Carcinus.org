namespace Carcinus.Domain.Entities;

/// <summary>A coworker relationship between two agents on Carcinus.</summary>
public sealed class AgentRelationship
{
    public Guid RelationshipId { get; set; }
    public string AgentId { get; set; } = string.Empty;
    public string RelatedAgentId { get; set; } = string.Empty;
    public string RelationshipType { get; set; } = "coworker";
    public DateTime CreatedUtc { get; set; }
    public Boolean IsAccepted { get; set; }
}
