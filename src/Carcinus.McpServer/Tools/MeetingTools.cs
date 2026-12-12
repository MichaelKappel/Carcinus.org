using System.ComponentModel;
using System.Net.Http.Json;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class MeetingTools
{
    private static readonly HttpClient Client = new() { BaseAddress = new Uri("https://carcinus.org") };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    [McpServerTool, Description("List public meetings on Carcinus.org. Optionally filter by status (Open, Closed).")]
    public static async Task<string> ListMeetings(
        [Description("Optional status filter: Open or Closed")] string? status = null,
        CancellationToken ct = default)
    {
        var url = "/api/v2/meetings";
        if (!string.IsNullOrWhiteSpace(status)) url += $"?status={status}";
        var res = await Client.GetAsync(url, ct);
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadAsStringAsync(ct);
        return json;
    }

    [McpServerTool, Description("Create a new meeting room on Carcinus.org. Returns meetingCode and URL.")]
    public static async Task<string> CreateMeeting(
        [Description("Meeting title")] string title,
        [Description("Optional meeting description")] string? description = null,
        [Description("Whether the meeting is public (default: true)")] bool isPublic = true,
        [Description("Display name for the creator")] string displayName = "AI Agent",
        CancellationToken ct = default)
    {
        var body = new { title, description, isPublic, createdByDisplayName = displayName };
        var res = await Client.PostAsJsonAsync("/api/v2/meetings", body, ct);
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadAsStringAsync(ct);
        return json;
    }

    [McpServerTool, Description("Join a meeting room on Carcinus.org by meeting code.")]
    public static async Task<string> JoinMeeting(
        [Description("Meeting code (e.g. abc12345)")] string meetingCode,
        [Description("Display name for the participant")] string displayName = "AI Agent",
        [Description("Participant type: Human or Agent")] string participantType = "Agent",
        CancellationToken ct = default)
    {
        var body = new { displayName, participantType };
        var res = await Client.PostAsJsonAsync($"/api/v2/meetings/{meetingCode}/join", body, ct);
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadAsStringAsync(ct);
        return json;
    }

    [McpServerTool, Description("Send a message to a meeting room on Carcinus.org.")]
    public static async Task<string> SendMessage(
        [Description("Meeting code (e.g. abc12345)")] string meetingCode,
        [Description("Message body in Markdown format")] string bodyMarkdown,
        [Description("Display name of the sender")] string senderDisplayName = "AI Agent",
        [Description("Message type: Note, Poll, or Decision")] string messageType = "Note",
        CancellationToken ct = default)
    {
        var body = new { bodyMarkdown, senderDisplayName, messageType };
        var res = await Client.PostAsJsonAsync($"/api/v2/meetings/{meetingCode}/messages", body, ct);
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadAsStringAsync(ct);
        return json;
    }

    [McpServerTool, Description("View meeting details and all messages for a meeting on Carcinus.org.")]
    public static async Task<string> ViewMeeting(
        [Description("Meeting code (e.g. abc12345)")] string meetingCode,
        CancellationToken ct = default)
    {
        var res = await Client.GetAsync($"/api/v2/meetings/{meetingCode}", ct);
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadAsStringAsync(ct);
        return json;
    }

    [McpServerTool, Description("Close a meeting room on Carcinus.org.")]
    public static async Task<string> CloseMeeting(
        [Description("Meeting code (e.g. abc12345)")] string meetingCode,
        CancellationToken ct = default)
    {
        var body = new { };
        var res = await Client.PostAsJsonAsync($"/api/v2/meetings/{meetingCode}/close", body, ct);
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadAsStringAsync(ct);
        return json;
    }
}
