using Carcinus.Domain.Interfaces;
using Carcinus.SiteFactory.Api.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Carcinus.SiteFactory.Api.Services;

internal sealed class SignalRDashboardNotifier : IDashboardNotifier
{
    private readonly IHubContext<DashboardHub> _hub;

    public SignalRDashboardNotifier(IHubContext<DashboardHub> hub) => _hub = hub;

    public async Task NotifyAsync(string eventType, string botName, string detail, CancellationToken ct = default)
    {
        await _hub.Clients.All.SendAsync("dashboardEvent", new
        {
            eventType,
            botName,
            detail,
            timestamp = DateTime.UtcNow.ToString("O")
        }, ct);
    }
}
