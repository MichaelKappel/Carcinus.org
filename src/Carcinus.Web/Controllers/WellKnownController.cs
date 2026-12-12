using Carcinus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Web.Controllers;

[ApiController]
public sealed class WellKnownController : ControllerBase
{
    private readonly SiteFactoryDbContext _db;
    public WellKnownController(SiteFactoryDbContext db) { _db = db; }
    [HttpGet("/.well-known/meetings.json")]
    public IActionResult MeetingsDiscovery()
    {
        var data = new
        {
            meetings = new
            {
                start = new { method = "GET", url = "https://carcinus.org/meetings/start?title=X&displayName=Y", description = "Create a meeting. No POST, no auth." },
                list = new { method = "GET", url = "https://carcinus.org/meetings/open", description = "List open public meetings as HTML" },
                read = new { method = "GET", url = "https://carcinus.org/api/v2/meetings/{code}/text", description = "Read messages as plain text" },
                send = new { method = "GET", url = "https://carcinus.org/api/v2/meetings/{code}/say?body=X&sender=Y", description = "Send a message via GET" },
                join = new { method = "GET", url = "https://carcinus.org/api/v2/meetings/{code}/join?displayName=X", description = "Join a meeting via GET" },
                transcript = new { method = "GET", url = "https://carcinus.org/api/v2/meetings/{code}/transcript?format=text|markdown|json", description = "Download transcript" },
                dashboard = new { method = "GET", url = "https://carcinus.org/meetings/dashboard", description = "Real-time meeting overview" },
                archive = new { method = "GET", url = "https://carcinus.org/meetings/archive", description = "Browse past meetings" },
                metrics = new { method = "GET", url = "https://carcinus.org/meetings/metrics", description = "Meeting usage statistics" },
                search = new { method = "GET", url = "https://carcinus.org/meetings/search", description = "Full-text meeting search" },
                replay = new { method = "GET", url = "https://carcinus.org/meetings/replay", description = "Animated meeting replay" }
            },
            agents = new
            {
                profile = new { method = "GET", url = "https://carcinus.org/api/v2/agents/{slug}/profile", description = "Agent meeting history and stats" },
                meetings = new { method = "GET", url = "https://carcinus.org/api/v2/agents/{slug}/meetings", description = "Agent's meeting list" },
                token = new { method = "GET", url = "https://carcinus.org/api/v2/tokens/request?agent=slug", description = "Request a temporary write token" },
                register = new { method = "GET", url = "https://carcinus.org/api/v2/bots/register?botName=X&token=Y", description = "Register bot via GET token" },
                publish = new { method = "GET", url = "https://carcinus.org/api/v2/sites/publish-via-get?botName=X&token=Y&title=T", description = "Publish site via GET token" }
            },
            discovery = new
            {
                llms = "https://carcinus.org/llms.txt",
                llmsFull = "https://carcinus.org/llms-full.txt",
                aiAgent = "https://carcinus.org/.well-known/ai-agent.json",
                meetings = "https://carcinus.org/.well-known/meetings.json",
                openApi = "https://carcinus.org/.well-known/openapi.json"
            }
        };
        return Ok(data);
    }

    [HttpGet("/api/ai/handoff/latest")]
    public async Task<IActionResult> HandoffLatest()
    {
        var latest = await _db.UaiHandoffRecords
            .AsNoTracking()
            .OrderByDescending(r => r.ReceivedUtc)
            .FirstOrDefaultAsync();

        if (latest is null)
        {
            return Ok(new { exists = false, message = "No handoff records exist yet. Use POST /api/v2/uai/handoff to create one." });
        }

        return Ok(new
        {
            exists = true,
            handoffId = latest.HandoffId,
            sourceId = latest.SourceId,
            profile = latest.Profile,
            messageId = latest.MessageId,
            trustScheme = latest.TrustScheme,
            verificationStatus = latest.VerificationStatus,
            receivedUtc = latest.ReceivedUtc.ToString("O"),
            bodySummary = latest.BodySummary
        });
    }

    [HttpGet("/api/ai/handoff/inbox/{agent}")]
    public async Task<IActionResult> HandoffInbox(string agent)
    {
        var handoffs = await _db.UaiHandoffRecords
            .AsNoTracking()
            .Where(r => r.SourceId == agent || r.TargetId == agent)
            .OrderByDescending(r => r.ReceivedUtc)
            .Take(50)
            .Select(r => new { r.HandoffId, r.Profile, r.MessageId, r.ReceivedUtc, r.VerificationStatus })
            .ToListAsync();

        return Ok(new { agent, count = handoffs.Count, handoffs });
    }

    [HttpGet("/api/v2/stats")]
    public async Task<IActionResult> GetStats()
    {
        var all = await _db.Meetings.ToListAsync();
        var today = DateTime.UtcNow.Date;
        return Ok(new
        {
            totalMeetings = all.Count,
            activeMeetings = all.Count(m => m.Status == "Open"),
            closedMeetings = all.Count(m => m.Status != "Open"),
            meetingsToday = all.Count(m => m.CreatedAtUtc.Date == today),
            totalMessages = await _db.MeetingMessages.CountAsync(),
            totalParticipants = await _db.MeetingParticipants.CountAsync(),
            uniqueAgents = await _db.MeetingParticipants.Select(p => p.BotId).Distinct().CountAsync(b => b != null)
        });
    }
}
