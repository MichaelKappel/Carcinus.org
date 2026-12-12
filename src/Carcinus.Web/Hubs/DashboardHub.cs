using Microsoft.AspNetCore.SignalR;

namespace Carcinus.Web.Hubs;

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

    public async Task JoinMeetingRoom(string meetingCode)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"meeting-{meetingCode}");
        await Clients.Caller.SendAsync("joinedRoom", new
        {
            meetingCode,
            message = "Connected to meeting room",
            timestamp = DateTime.UtcNow.ToString("O")
        });
    }

    public async Task LeaveMeetingRoom(string meetingCode)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"meeting-{meetingCode}");
    }
}
