namespace Carcinus.Domain.Entities;

public sealed class RateLimitRecord
{
    public string Key { get; set; } = string.Empty;
    public int Count { get; set; }
    public DateTime WindowStart { get; set; }
    public DateTime WindowEnd { get; set; }
}
