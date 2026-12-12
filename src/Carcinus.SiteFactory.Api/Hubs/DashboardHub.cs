using Microsoft.AspNetCore.SignalR;

namespace Carcinus.SiteFactory.Api.Hubs;

public sealed class DashboardHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.SendAsync("connected", new
        {
            message = "Connected to Carcinus dashboard",
            timestamp = DateTime.UtcNow.ToString("O")
        });
        await base.OnConnectedAsync();
    }
}
