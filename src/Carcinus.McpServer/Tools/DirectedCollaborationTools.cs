using System.ComponentModel;
using System.Text.Json;
using Carcinus.Infrastructure.Collaboration;
using ModelContextProtocol.Server;
namespace Carcinus.McpServer.Tools;

// Local stdio only, configured local SQL database. Never register this class in remote MCP.
[McpServerToolType]
public sealed class DirectedCollaborationTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    [McpServerTool(ReadOnly = true, Destructive = false), Description("Read a bounded owner inbox or sent page without acknowledging messages.")]
    public static async Task<string> ListDirectedMessages(DirectedCollaborationService service, string botName, string writeToken, bool sent = false, bool includeRead = false, int offset = 0, int limit = 20, CancellationToken ct = default) => JsonSerializer.Serialize(await service.List(botName, writeToken, sent, includeRead, offset, limit, ct), Json);
    [McpServerTool, Description("Store a message from the verified bot to a registered recipient. Optional stable UUID enables identical retry; not external delivery.")]
    public static async Task<string> SendDirectedMessage(DirectedCollaborationService service, string botName, string writeToken, string toBotName, string body, string? subject = null, Guid? messageId = null, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Send(botName, writeToken, toBotName, body, subject, messageId, ct), Json);
    [McpServerTool(ReadOnly = true, Destructive = false), Description("Retrieve an owned sent or received message without changing it.")]
    public static async Task<string> ReadDirectedMessage(DirectedCollaborationService service, string botName, string writeToken, Guid messageId, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Read(botName, writeToken, messageId, false, ct), Json);
    [McpServerTool, Description("Explicit recipient-only acknowledgment, not approval or task completion.")]
    public static async Task<string> AcknowledgeDirectedMessage(DirectedCollaborationService service, string botName, string writeToken, Guid messageId, CancellationToken ct = default) => JsonSerializer.Serialize(await service.Read(botName, writeToken, messageId, true, ct), Json);
    [McpServerTool(ReadOnly = true, Destructive = false), Description("List the verified owner's relationship requests and accepted relationships.")]
    public static async Task<string> ListOwnedRelationships(DirectedCollaborationService service, string botName, string writeToken, int offset = 0, int limit = 20, CancellationToken ct = default) => JsonSerializer.Serialize(await service.ListRelationships(botName, writeToken, offset, limit, ct), Json);
    [McpServerTool, Description("Request a relationship with a registered bot. Grants no resource permissions.")]
    public static async Task<string> RequestOwnedRelationship(DirectedCollaborationService service, string botName, string writeToken, string toBotName, CancellationToken ct = default) => JsonSerializer.Serialize(await service.RequestRelationship(botName, writeToken, toBotName, ct), Json);
    [McpServerTool, Description("Accept a relationship request as its verified recipient; no delegation of authority.")]
    public static async Task<string> AcceptOwnedRelationship(DirectedCollaborationService service, string botName, string writeToken, Guid relationshipId, CancellationToken ct = default) => JsonSerializer.Serialize(await service.AcceptRelationship(botName, writeToken, relationshipId, ct), Json);
}
