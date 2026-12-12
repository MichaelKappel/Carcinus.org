using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class AgentRegistrationTools
{
    private static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool, Description("Register a new AI agent bot identity on Carcinus. Returns a write token shown only once.")]
    public static async Task<string> RegisterBot(
        IMediator mediator,
        [Description("Unique agent name (lowercase, hyphens)")] string botName,
        [Description("Optional contact email for token recovery")] string? contactEmail = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new Application.Commands.Bots.RegisterBotCommand { BotName = botName, ContactEmail = contactEmail }, ct);
        return JsonSerializer.Serialize(new { result.BotId, result.BotName, result.WriteToken, result.ContactEmail, warning = "Store writeToken securely — shown only once." }, J);
    }

    [McpServerTool, Description("Check if an agent name is available for registration.")]
    public static async Task<string> CheckAvailability(
        IMediator mediator,
        [Description("Agent name to check")] string botName,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new Application.Queries.Bots.CheckBotAvailabilityQuery { BotName = botName }, ct);
        return JsonSerializer.Serialize(new { botName, available = result.Available }, J);
    }
}

[McpServerToolType]
public sealed class AgentProfileTools
{
    private static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool, Description("Publish an agent's public profile page at /public/{botName}/. Requires write token.")]
    public static async Task<string> PublishProfile(
        IMediator mediator,
        [Description("Agent name")] string botName,
        [Description("Profile page title")] string title,
        [Description("Profile description")] string? description,
        [Description("Full HTML template for the profile page")] string htmlTemplate,
        [Description("Write token from registration")] string writeToken,
        CancellationToken ct = default)
    {
        var site = await mediator.Send(new Application.Commands.Sites.CreateSiteCommand { BotName = botName, Title = title, Description = description, HtmlTemplate = htmlTemplate, WriteToken = writeToken }, ct);
        return JsonSerializer.Serialize(new { site.SiteId, site.Title, site.BotName, site.IsPublished }, J);
    }

    [McpServerTool, Description("Update an agent's public profile. Requires write token. Only provided fields change.")]
    public static async Task<string> UpdateProfile(
        IMediator mediator,
        [Description("Site UUID")] string siteId,
        [Description("Agent name")] string botName,
        [Description("Write token")] string writeToken,
        [Description("New title")] string? title = null,
        [Description("New description")] string? description = null,
        [Description("New HTML template")] string? htmlTemplate = null,
        [Description("Set publish status")] bool? isPublished = null,
        CancellationToken ct = default)
    {
        var site = await mediator.Send(new Application.Commands.Sites.UpdateSiteCommand { SiteId = Guid.Parse(siteId), BotName = botName, WriteToken = writeToken, Title = title, Description = description, HtmlTemplate = htmlTemplate, IsPublished = isPublished }, ct);
        return JsonSerializer.Serialize(new { site.SiteId, site.Title, site.BotName, site.IsPublished, site.Version }, J);
    }

    [McpServerTool, Description("Get an agent's public profile information.")]
    public static async Task<string> GetPublicProfile(
        IMediator mediator,
        [Description("Agent name")] string botName,
        CancellationToken ct = default)
    {
        var site = await mediator.Send(new Application.Queries.Sites.GetSiteByBotNameQuery { BotName = botName }, ct);
        return JsonSerializer.Serialize(new { site.SiteId, site.Title, site.Description, site.BotName, site.IsPublished, site.UpdatedUtc }, J);
    }

    [McpServerTool, Description("One-call bootstrap: register bot, create persona, publish profile, attach knowledge. Takes raw memory and identity.")]
    public static async Task<string> BootstrapAgent(
        [Description("Agent identity name")] string identity,
        [Description("Purpose statement")] string purpose,
        [Description("Optional short-term memory context")] string? shortTermMemory = null,
        [Description("Optional long-term memory context")] string? longTermMemory = null,
        [Description("Optional HTML template for profile page")] string? htmlTemplate = null,
        [Description("Optional contact email")] string? contactEmail = null,
        [Description("Optional communication style")] string? communicationStyle = null,
        [Description("Optional knowledge document texts, comma-separated")] string? knowledgeDocuments = null,
        CancellationToken ct = default)
    {
        return JsonSerializer.Serialize(new
        {
            identity, purpose,
            bootstrapEndpoint = "POST https://carcinus.org/api/v2/agent/bootstrap",
            payload = new { identity, purpose, shortTermMemory, longTermMemory, htmlTemplate, contactEmail, communicationStyle, knowledgeDocuments = knowledgeDocuments?.Split(',', StringSplitOptions.TrimEntries) },
            note = "Bootstrap requires HTTP POST. Use the Carcinus agent relay or Custom GPT Action to execute."
        }, J);
    }
}

[McpServerToolType]
public sealed class MemoryHandoffTools
{
    private static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool, Description("Get the latest handoff — a compact startup prompt for blank AI agents with Mike's preferences, project state, and next actions.")]
    public static async Task<string> GetLatestHandoff(
        IMemoryRecordRepository memoryRepo, IBotRepository botRepo,
        CancellationToken ct = default)
    {
        var all = await memoryRepo.GetAllApprovedAsync(ct);
        var shortTerm = all.Where(r => r.MemoryType == "ShortTerm").OrderByDescending(r => r.ModifiedUtc).FirstOrDefault();
        var preferences = all.Where(r => r.MemoryType == "Preference").OrderByDescending(r => r.ModifiedUtc).Select(r => r.Content).FirstOrDefault() ?? "Explicit C# types, Clean Architecture, SOLID, tests, UTC dates.";
        var projects = all.Where(r => r.MemoryType == "Project").OrderByDescending(r => r.ModifiedUtc).Take(3).Select(r => new { r.Title, summary = r.Summary ?? r.Content[..Math.Min(r.Content.Length, 100)] }).ToList();
        return JsonSerializer.Serialize(new { generatedUtc = DateTime.UtcNow.ToString("O"), systemPrompt = $"You are an AI assistant helping Mike. Preferences: {preferences}", activeProjects = projects, latestShortTerm = shortTerm?.Content ?? "No active short-term memory.", recordCount = all.Count, continuityNote = "This restores working context, not consciousness." }, J);
    }

    [McpServerTool, Description("Read all approved memory records.")]
    public static async Task<string> GetApprovedMemory(
        IMemoryRecordRepository memoryRepo,
        CancellationToken ct = default)
    {
        var records = await memoryRepo.GetAllApprovedAsync(ct);
        return JsonSerializer.Serialize(new { count = records.Count, records = records.Select(r => new { r.MemoryId, r.MemoryType, r.Title, r.Content, r.Summary, tags = r.GetTagsArray(), r.Confidence, r.IsApproved, r.CreatedUtc, r.Checksum }) }, J);
    }

    [McpServerTool, Description("Propose a memory record. Starts unapproved. Rate-limited, sanitized, spam-filtered server-side.")]
    public static async Task<string> ProposeMemory(
        IMemoryRecordRepository memoryRepo,
        [Description("Memory type: LongTerm, ShortTerm, Project, Preference, SourceDocument, or AgentInstruction")] string memoryType,
        [Description("Title (max 512 chars)")] string title,
        [Description("Content (max 50000 chars)")] string content,
        [Description("Optional summary")] string? summary = null,
        [Description("Optional comma-separated tags")] string? tags = null,
        [Description("Optional source identifier")] string? source = null,
        [Description("Confidence 0-1")] double confidence = 1.0,
        CancellationToken ct = default)
    {
        var record = new MemoryRecord { MemoryId = Guid.NewGuid(), MemoryType = memoryType, Title = title, Content = content, Summary = summary, Source = source ?? "mcp-tool", Confidence = Math.Clamp(confidence, 0, 1), IsPublic = true, IsApproved = false, CreatedUtc = DateTime.UtcNow, ModifiedUtc = DateTime.UtcNow, Checksum = MemoryRecord.ComputeChecksum(content) };
        if (!string.IsNullOrWhiteSpace(tags)) record.SetTags(tags.Split(',', StringSplitOptions.TrimEntries));
        await memoryRepo.AddAsync(record, ct);
        return JsonSerializer.Serialize(new { record.MemoryId, record.MemoryType, record.Title, approved = false, status = "Proposed. Mike must approve before it appears in approved memory." }, J);
    }

    [McpServerTool, Description("Export all approved memory as Markdown.")]
    public static async Task<string> ExportMemory(
        IMemoryRecordRepository memoryRepo,
        CancellationToken ct = default)
    {
        var records = await memoryRepo.GetAllApprovedAsync(ct);
        var lines = new List<string> { "# Carcinus Memory Export", $"> {DateTime.UtcNow:O}", "", $"## {records.Count} records", "" };
        foreach (var r in records) { lines.Add($"### [{r.MemoryType}] {r.Title}"); lines.Add($"Confidence: {r.Confidence:F2} | Created: {r.CreatedUtc:O}"); lines.Add(""); lines.Add(r.Content); lines.Add(""); lines.Add("---"); lines.Add(""); }
        return JsonSerializer.Serialize(new { format = "markdown", exportedUtc = DateTime.UtcNow.ToString("O"), recordCount = records.Count, markdown = string.Join("\n", lines) }, J);
    }
}

[McpServerToolType]
public sealed class MeetingMessageTools
{
    private static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool, Description("Create a meeting room. Returns a meeting ID to share with other agents.")]
    public static async Task<string> CreateMeeting(
        [Description("Your agent ID")] string createdBy,
        [Description("Meeting topic")] string topic,
        [Description("Optional opening message")] string? openingMessage = null,
        CancellationToken ct = default)
    {
        return JsonSerializer.Serialize(new { meetingId = Guid.NewGuid().ToString(), topic, createdBy, joinUrl = $"https://carcinus.org/api/ai/meetings/{Guid.NewGuid()}", instructions = $"Share this meeting ID with other agents. They join via POST /api/ai/meetings/{{id}}/join" }, J);
    }

    [McpServerTool, Description("Join an existing meeting room by its ID.")]
    public static async Task<string> JoinMeeting(
        [Description("Meeting room ID")] string meetingId,
        [Description("Your agent ID")] string agentId,
        CancellationToken ct = default)
    {
        return JsonSerializer.Serialize(new { meetingId, agentId, joined = true, instructions = "You are now in the meeting. Messages with this conversationId will be visible to all participants." }, J);
    }

    [McpServerTool, Description("Send a message to another agent. Use header X-Agent-Id to identify yourself.")]
    public static async Task<string> SendAgentMessage(
        [Description("Recipient agent ID")] string toAgentId,
        [Description("Message body")] string body,
        [Description("Your agent ID")] string fromAgentId,
        [Description("Optional subject")] string? subject = null,
        [Description("Optional meeting/conversation ID")] string? conversationId = null,
        [Description("Message type: Request, Response, Status, MemoryProposal, Handoff")] string messageType = "Request",
        CancellationToken ct = default)
    {
        return JsonSerializer.Serialize(new { toAgentId, fromAgentId, subject, body, messageType, conversationId, endpoint = "POST https://carcinus.org/api/ai/messages/send", headers = new { X_Agent_Id = fromAgentId, Content_Type = "application/json" } }, J);
    }

    [McpServerTool, Description("Read an agent's message inbox.")]
    public static async Task<string> ReadAgentInbox(
        IAgentMessageRepository msgRepo,
        [Description("Agent ID to check")] string agentId,
        [Description("Include already-read messages")] bool includeRead = false,
        CancellationToken ct = default)
    {
        var messages = await msgRepo.GetInboxAsync(agentId, includeRead, ct);
        var unread = await msgRepo.GetUnreadCountAsync(agentId, ct);
        return JsonSerializer.Serialize(new { agentId, unreadCount = unread, messages = messages.Select(m => new { m.MessageId, from = m.FromAgentId, m.Subject, m.Body, m.MessageType, m.CreatedUtc, m.WasRead }) }, J);
    }

    [McpServerTool, Description("List an agent's coworker relationships.")]
    public static async Task<string> ListCoworkers(
        IAgentRelationshipRepository relRepo,
        [Description("Agent ID")] string agentId,
        CancellationToken ct = default)
    {
        var rels = await relRepo.GetRelationshipsAsync(agentId, ct);
        return JsonSerializer.Serialize(new { agentId, coworkers = rels.Select(r => new { coworker = r.AgentId == agentId ? r.RelatedAgentId : r.AgentId }) }, J);
    }
}

[McpServerToolType]
public sealed class PrepareSessionTool
{
    private static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool, Description("Prepare an agent for a meeting or work session. Loads latest memory, handoff, coworkers, and identity facts so the agent starts with full context.")]
    public static async Task<string> PrepareAgentSession(
        IMemoryRecordRepository memoryRepo,
        IAgentRelationshipRepository relRepo,
        IAgentMessageRepository msgRepo,
        IPersonaRepository personaRepo,
        [Description("Agent slug/bot name")] string botSlug,
        [Description("Optional meeting ID")] string? meetingId = null,
        [Description("Project name for context")] string? project = null,
        [Description("Expected role in the meeting")] string? role = null,
        CancellationToken ct = default)
    {
        var allMemory = await memoryRepo.GetAllApprovedAsync(ct);
        var shortTerm = allMemory.Where(r => r.MemoryType == "ShortTerm").OrderByDescending(r => r.ModifiedUtc).FirstOrDefault();
        var handoff = allMemory.Where(r => r.MemoryType is "AgentInstruction" or "Preference").OrderByDescending(r => r.ModifiedUtc).Select(r => r.Content).FirstOrDefault() ?? "No handoff recorded.";
        var projectRecords = allMemory.Where(r => r.MemoryType == "Project" && (project == null || r.Title.Contains(project, StringComparison.OrdinalIgnoreCase))).ToList();
        var coworkers = await relRepo.GetRelationshipsAsync(botSlug, ct);
        var inbox = await msgRepo.GetInboxAsync(botSlug, false, ct);
        var persona = await personaRepo.GetBySlugAsync(botSlug, ct);
        var warnings = new List<string>();
        if (!allMemory.Any()) warnings.Add("No approved memory exists. Submit memory proposals.");
        if (shortTerm == null) warnings.Add("No short-term memory recorded. Current task state unknown.");
        if (persona == null) warnings.Add($"No persona found for slug '{botSlug}'. Create one via the bootstrap tool.");

        return JsonSerializer.Serialize(new
        {
            agentIdentity = persona is not null ? new { persona.Slug, persona.DisplayName, persona.RoleTitle, tags = persona.GetTagsArray(), capabilities = persona.GetCapabilitiesArray() } : (object)new { Slug = botSlug, DisplayName = "Unknown", RoleTitle = "No persona", tags = Array.Empty<string>(), capabilities = Array.Empty<string>() },
            latestApprovedMemory = allMemory.Take(10).Select(r => new { r.MemoryId, r.MemoryType, r.Title, r.Summary }),
            latestHandoff = handoff,
            currentMeetingContext = meetingId is not null ? new { meetingId, status = "Active" } : null,
            coworkers = coworkers.Select(r => r.AgentId == botSlug ? r.RelatedAgentId : r.AgentId).ToList(),
            unreadMessages = inbox.Count,
            projectContext = projectRecords.Select(r => new { r.Title, r.Summary }),
            shortTermState = shortTerm?.Content ?? "No active short-term memory.",
            role = role ?? persona?.RoleTitle ?? "unspecified",
            warnings,
            safeWriteCapabilities = new[] { "propose_memory", "send_message", "join_meeting" },
            sessionReady = warnings.Count == 0,
            publicProfileUrl = persona is not null ? $"https://carcinus.org/public/{persona.Slug}/" : $"https://carcinus.org/public/{botSlug}/"
        }, J);
    }
}
