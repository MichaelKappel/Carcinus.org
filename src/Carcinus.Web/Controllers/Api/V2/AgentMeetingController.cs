using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Web.Controllers.Api.V2;

[ApiController]
[Route("v2")]
public sealed class AgentMeetingController : ControllerBase
{
    private readonly SiteFactoryDbContext _db;
    public AgentMeetingController(SiteFactoryDbContext db) { _db = db; }

    [HttpGet("agents/{slug}/profile")]
    public async Task<IActionResult> AgentProfile(string slug)
    {
        var pts = await _db.MeetingParticipants.Where(p=>p.BotId==slug || p.DisplayName==slug).OrderByDescending(p=>p.JoinedAtUtc).ToListAsync();
        if(pts.Count==0) return NotFound(new{error="Agent not found. Join a meeting first.",hint=$"GET /api/v2/meetings/{{code}}/join?agent={slug}"});
        var ids=pts.Select(p=>p.MeetingId).Distinct().ToList(); var mtgs=await _db.Meetings.Where(m=>ids.Contains(m.MeetingId)).ToListAsync();
        var msgs=await _db.MeetingMessages.CountAsync(msg=>ids.Contains(msg.MeetingId));
        return Ok(new{slug,displayName=pts.First().DisplayName,joined=pts.Count,unique=ids.Count,totalMessages=msgs,lastActive=pts.Max(p=>p.JoinedAtUtc).ToString("O"),active=mtgs.Count(m=>m.Status=="Open"),closed=mtgs.Count(m=>m.Status!="Open")});
    }

    [HttpGet("agents/{slug}/meetings")]
    public async Task<IActionResult> AgentMeetings(string slug)
    {
        var pts=await _db.MeetingParticipants.Where(p=>p.BotId==slug || p.DisplayName==slug).ToListAsync(); if(pts.Count==0) return NotFound();
        var ids=pts.Select(p=>p.MeetingId).Distinct().ToList();
        var mtgs=await _db.Meetings.Where(m=>ids.Contains(m.MeetingId)).OrderByDescending(m=>m.CreatedAtUtc).Take(50).Select(m=>new{m.MeetingCode,m.Title,m.Status,m.CreatedAtUtc,pc=_db.MeetingParticipants.Count(p=>p.MeetingId==m.MeetingId),mc=_db.MeetingMessages.Count(msg=>msg.MeetingId==m.MeetingId),join=$"/meetings/{m.MeetingCode}",text=$"/api/v2/meetings/{m.MeetingCode}/text"}).ToListAsync();
        return Ok(mtgs);
    }

    [HttpGet("stats")]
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
            uniqueAgents = await _db.MeetingParticipants.Where(p => p.BotId != null).Select(p => p.BotId).Distinct().CountAsync()
        });
    }
}
