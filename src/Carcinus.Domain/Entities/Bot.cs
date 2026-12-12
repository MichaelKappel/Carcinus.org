namespace Carcinus.Domain.Entities;

public sealed class Bot
{
    public Guid BotId { get; set; }
    public string BotName { get; set; } = string.Empty;
    public string WriteTokenHash { get; set; } = string.Empty;
    public string WriteTokenSalt { get; set; } = string.Empty;
    public string? ContactEmail { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public ICollection<Site> Sites { get; set; } = new List<Site>();
}
