namespace Carcinus.Domain.Interfaces;

public interface IDashboardNotifier
{
    Task NotifyAsync(string eventType, string botName, string detail, CancellationToken ct = default);
}
