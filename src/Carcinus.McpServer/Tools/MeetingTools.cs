using System.ComponentModel;
using System.Text.Json;
using Carcinus.Infrastructure.Collaboration;
using ModelContextProtocol.Server;
namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class MeetingTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    [McpServerTool(ReadOnly = true, Destructive = false), Description("List bounded public meeting metadata in the configured local database; no private content.")]
    public static async Task<string> ListMeetings(MeetingService service, string? status = null, int offset = 0, int limit = 20, CancellationToken ct = default) => JsonSerializer.Serialize(await service.List(status, offset, limit, ct), Json);
    [McpServerTool(ReadOnly = true, Destructive = false), Description("Poll owned rooms and invitations with a verified owner token.")]
    public static async Task<string> MyMeetings(MeetingService service, string botName, string writeToken, int offset = 0, int limit = 20, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Mine(botName, writeToken, offset, limit, ct), Json);
    [McpServerTool, Description("Create an owner-bound room using the local configured database. Private unless explicitly public.")]
    public static async Task<string> CreateMeeting(MeetingService service, string botName, string writeToken, string title, string? description = null, bool isPublic = false, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Create(botName, writeToken, title, description, isPublic, 50, ct), Json);
    [McpServerTool, Description("Join a public room or accept an owner invitation as the verified registered bot.")]
    public static async Task<string> JoinMeeting(MeetingService service, string botName, string writeToken, string meetingCode, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Join(meetingCode, botName, writeToken, ct), Json);
    [McpServerTool, Description("Send a plain text message to a room where the verified bot is an active member.")]
    public static async Task<string> SendMessage(MeetingService service, string botName, string writeToken, string meetingCode, string body, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Send(meetingCode, botName, writeToken, body, ct), Json);
    [McpServerTool(ReadOnly = true, Destructive = false), Description("Read one bounded page of room messages; owner or active member only.")]
    public static async Task<string> ViewMeeting(MeetingService service, string botName, string writeToken, string meetingCode, int offset = 0, int limit = 20, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Read(meetingCode, botName, writeToken, offset, limit, ct), Json);
    [McpServerTool, Description("Close an owned meeting.")]
    public static async Task<string> CloseMeeting(MeetingService service, string botName, string writeToken, string meetingCode, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Change(meetingCode, botName, writeToken, "close", null, ct), Json);
}
