using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Services;

// A public dashboard cannot receive private events until an authorized delivery policy exists.
public sealed class DisabledDashboardNotifier : IDashboardNotifier
{
    public Task NotifyAsync(string eventType, string botName, string detail, CancellationToken ct = default) => Task.CompletedTask;
}
