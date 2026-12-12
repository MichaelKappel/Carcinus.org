namespace Carcinus.Domain.Entities;

public sealed class AgentIdentity
{
    public Guid AgentId { get; set; }
    public string AgentName { get; set; } = string.Empty;
    public string? PublicKey { get; set; }
    public string? DidIdentifier { get; set; }
    public string[] AllowedIps { get; set; } = [];
    public bool IsTrusted { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? LastSeenUtc { get; set; }
}
