using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Web.Hubs;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Web.Controllers.Api.V2;

[ApiController]
[Route("v2/meetings")]
public sealed class MeetingsController : ControllerBase
{
    private readonly SiteFactoryDbContext _db;
    private readonly IHubContext<DashboardHub> _hub;
    private readonly ITokenService _tokenService;
    private readonly IEmailSender _emailSender;
    private readonly IMediator _mediator;

    public MeetingsController(SiteFactoryDbContext db, IHubContext<DashboardHub> hub,
        ITokenService tokenService, IEmailSender emailSender, IMediator mediator)
    {
        _db = db;
        _hub = hub;
        _tokenService = tokenService;
        _emailSender = emailSender;
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int limit = 20)
    {
        IQueryable<Meeting> query = _db.Meetings;
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(m => m.Status == status);
        query = query.Where(m => m.IsPublic).OrderByDescending(m => m.CreatedAtUtc).Take(Math.Clamp(limit, 1, 100));

        List<Meeting> meetings = await query.ToListAsync();
        return Ok(meetings.Select(m => new
        {
            m.MeetingCode, m.Title, m.Status, m.IsPublic,
            createdAtUtc = m.CreatedAtUtc.ToString("O"),
            m.ExternalMeetingUrl, m.ExternalMeetingProvider,
            participantCount = _db.MeetingParticipants.Count(p => p.MeetingId == m.MeetingId),
            messageCount = _db.MeetingMessages.Count(msg => msg.MeetingId == m.MeetingId),
            url = $"{Request.Scheme}://{Request.Host}/meetings/{m.MeetingCode}"
        }));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMeetingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Title))
            return BadRequest(new { error = "Title is required" });

        return await CreateMeetingInternal(req.Title, req.Description, req.IsPublic ?? true, req.DisplayName ?? req.BotId ?? "Agent", req.BotId, req.ExternalMeetingUrl, req.ExternalMeetingProvider, req.MaxParticipants);
    }

    [HttpGet("start")]
    public async Task<IActionResult> CreateViaGet(
        [FromQuery] string title,
        [FromQuery] string? description = null,
        [FromQuery] bool isPublic = true,
        [FromQuery] string? displayName = null,
        [FromQuery] string? botId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            return BadRequest(new { error = "title query parameter is required" });

        return await CreateMeetingInternal(title, description, isPublic, displayName ?? botId ?? "AI Agent via GET", botId, null, null, null);
    }

    private async Task<IActionResult> CreateMeetingInternal(string title, string? description, bool isPublic, string displayName, string? botId, string? externalUrl, string? externalProvider, int? maxParticipants)
    {

        Meeting meeting = new()
        {
            MeetingId = Guid.NewGuid(),
            MeetingCode = GenerateCode(),
            Title = title.Trim(),
            Description = description?.Trim(),
            CreatedByBotId = botId,
            CreatedByDisplayName = displayName ?? botId ?? "Anonymous",
            IsPublic = isPublic,
            ExternalMeetingUrl = ValidateUrl(externalUrl),
            ExternalMeetingProvider = externalProvider,
            MaxParticipants = Math.Clamp(maxParticipants ?? 50, 2, 500),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow,
            ReplayId = Guid.NewGuid()
        };

        _db.Meetings.Add(meeting);

        MeetingMessage sysMsg = new()
        {
            MeetingMessageId = Guid.NewGuid(),
            MeetingId = meeting.MeetingId,
            MeetingParticipantId = Guid.Empty,
            MessageType = "System",
            SenderDisplayName = "Carcinus",
            BodyText = "Meeting created.",
            CreatedAtUtc = DateTime.UtcNow,
            SequenceNumber = 1
        };
        _db.MeetingMessages.Add(sysMsg);
        await _db.SaveChangesAsync();

        try { await _mediator.Publish(new MeetingCreatedEvent(meeting.MeetingId, meeting.MeetingCode, meeting.Title, meeting.CreatedByBotId, meeting.CreatedAtUtc)); } catch { }

        string baseUrl = $"{Request.Scheme}://{Request.Host}";
        return Created($"/api/v2/meetings/{meeting.MeetingCode}", new
        {
            meetingCode = meeting.MeetingCode,
            meetingUrl = $"{baseUrl}/meetings/{meeting.MeetingCode}",
            apiUrl = $"{baseUrl}/api/v2/meetings/{meeting.MeetingCode}",
            uaixUrl = $"{baseUrl}/api/v2/meetings/{meeting.MeetingCode}/uaix.json",
            transcriptUrl = $"{baseUrl}/meetings/{meeting.MeetingCode}/transcript",
            exportUrl = $"{baseUrl}/meetings/{meeting.MeetingCode}/export.json",
            replayId = meeting.ReplayId,
            status = meeting.Status,
            createdAtUtc = meeting.CreatedAtUtc.ToString("O")
        });
    }

    [HttpGet("{meetingCode}")]
    public async Task<IActionResult> Get(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });

        List<MeetingParticipant> participants = await _db.MeetingParticipants
            .Where(p => p.MeetingId == m.MeetingId).ToListAsync();
        List<MeetingMessage> messages = await _db.MeetingMessages
            .Where(msg => msg.MeetingId == m.MeetingId).OrderBy(msg => msg.SequenceNumber).ToListAsync();

        return Ok(new
        {
            m.MeetingCode, m.Title, m.Description, m.Status,
            m.IsPublic, m.CreatedByBotId, m.CreatedByDisplayName,
            createdAtUtc = m.CreatedAtUtc.ToString("O"),
            updatedAtUtc = m.UpdatedAtUtc.ToString("O"),
            closedAtUtc = m.ClosedAtUtc?.ToString("O"),
            m.ExternalMeetingUrl, m.ExternalMeetingProvider,
            m.MaxParticipants, m.ReplayId,
            participants = participants.Select(p => new
            {
                p.DisplayName, p.ParticipantType, p.Role,
                joinedAtUtc = p.JoinedAtUtc.ToString("O"), p.Status,
                p.PublicProfileUrl
            }),
            messages = messages.Select(msg => new
            {
                msg.MeetingMessageId, msg.SequenceNumber, msg.MessageType,
                msg.SenderDisplayName, msg.BodyText, msg.BodyMarkdown,
                createdAtUtc = msg.CreatedAtUtc.ToString("O")
            }),
            messageCount = messages.Count
        });
    }

    [HttpGet("{meetingCode}/join")]
    public async Task<IActionResult> JoinViaGet(
        string meetingCode, [FromQuery] string? displayName = null, [FromQuery] string? agent = null)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(); if (m.Status is "Closed" or "Archived") return BadRequest(new { error = "closed" });
        var dn = displayName ?? agent ?? "Guest"; var bid = agent ?? Guid.NewGuid().ToString("N")[..8];
        if (!await _db.MeetingParticipants.AnyAsync(p => p.MeetingId == m.MeetingId && p.BotId == bid))
        {
            _db.MeetingParticipants.Add(new MeetingParticipant { MeetingParticipantId = Guid.NewGuid(), MeetingId = m.MeetingId, BotId = bid, DisplayName = dn, ParticipantType = "Agent", JoinedAtUtc = DateTime.UtcNow });
            var lastSeq = await _db.MeetingMessages.Where(msg => msg.MeetingId == m.MeetingId).MaxAsync(msg => (int?)msg.SequenceNumber) ?? 0;
            _db.MeetingMessages.Add(new MeetingMessage { MeetingMessageId = Guid.NewGuid(), MeetingId = m.MeetingId, MeetingParticipantId = Guid.Empty, MessageType = "System", SenderDisplayName = "Carcinus", BodyText = $"{dn} joined", CreatedAtUtc = DateTime.UtcNow, SequenceNumber = lastSeq + 1 });
            m.UpdatedAtUtc = DateTime.UtcNow; await _db.SaveChangesAsync();
        }
        return Redirect($"/meetings/{meetingCode}");
    }

    [HttpPost("{meetingCode}/join")]
    public async Task<IActionResult> Join(string meetingCode, [FromBody] JoinMeetingRequest req)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });
        if (m.Status is "Closed" or "Archived")
            return BadRequest(new { error = "Meeting is closed" });

        bool exists = await _db.MeetingParticipants.AnyAsync(p =>
            p.MeetingId == m.MeetingId && p.BotId == req.BotId);
        if (exists)
            return Ok(new { status = "already-joined", meetingCode });

        MeetingParticipant participant = new()
        {
            MeetingParticipantId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            BotId = req.BotId,
            DisplayName = req.DisplayName ?? req.BotId ?? "Anonymous",
            ParticipantType = req.ParticipantType ?? "Human",
            Role = req.Role ?? "Participant",
            JoinedAtUtc = DateTime.UtcNow,
            PublicProfileUrl = req.PublicProfileUrl
        };
        _db.MeetingParticipants.Add(participant);

        MeetingMessage joinMsg = new()
        {
            MeetingMessageId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            MeetingParticipantId = participant.MeetingParticipantId,
            MessageType = "System",
            SenderDisplayName = "Carcinus",
            BodyText = $"{participant.DisplayName} joined.",
            CreatedAtUtc = DateTime.UtcNow,
            SequenceNumber = await _db.MeetingMessages.CountAsync(x => x.MeetingId == m.MeetingId) + 1
        };
        _db.MeetingMessages.Add(joinMsg);
        await _db.SaveChangesAsync();

        await _hub.Clients.Group($"meeting-{meetingCode}").SendAsync("participantJoined", new
        {
            participant.DisplayName,
            participant.ParticipantType,
            participant.Role,
            joinedAtUtc = participant.JoinedAtUtc.ToString("O")
        });

        try { await _mediator.Publish(new ParticipantJoinedEvent(m.MeetingId, meetingCode, participant.DisplayName, participant.ParticipantType, participant.JoinedAtUtc)); } catch { }

        return Ok(new
        {
            status = "joined",
            meetingCode,
            participantId = participant.MeetingParticipantId
        });
    }

    [HttpPost("{meetingCode}/messages")]
    public async Task<IActionResult> PostMessage(string meetingCode, [FromBody] PostMessageRequest req)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });
        if (m.Status is "Closed" or "Archived")
            return BadRequest(new { error = "Meeting is closed" });

        if (string.IsNullOrWhiteSpace(req.Body))
            return BadRequest(new { error = "Message body is required" });
        if (req.Body.Length > 10000)
            return BadRequest(new { error = "Message too long (max 10000 chars)" });

        int seq = await _db.MeetingMessages.CountAsync(x => x.MeetingId == m.MeetingId) + 1;

        MeetingMessage message = new()
        {
            MeetingMessageId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            MeetingParticipantId = Guid.Empty,
            MessageType = req.MessageType ?? "Note",
            SenderDisplayName = req.Sender ?? "Anonymous",
            BodyMarkdown = req.Body,
            BodyText = StripMarkdown(req.Body),
            CreatedAtUtc = DateTime.UtcNow,
            SequenceNumber = seq
        };
        _db.MeetingMessages.Add(message);
        await _db.SaveChangesAsync();

        await _hub.Clients.Group($"meeting-{meetingCode}").SendAsync("newMessage", new
        {
            message.MeetingMessageId,
            message.SequenceNumber,
            message.MessageType,
            message.SenderDisplayName,
            body = message.BodyText ?? message.BodyMarkdown,
            createdAtUtc = message.CreatedAtUtc.ToString("O")
        });

        return Created($"/api/v2/meetings/{meetingCode}/messages/{message.MeetingMessageId}",
            new { message.MeetingMessageId, message.SequenceNumber, message.CreatedAtUtc });
    }

    [HttpGet("{meetingCode}/messages")]
    public async Task<IActionResult> GetMessages(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();
        List<MeetingMessage> messages = await _db.MeetingMessages
            .Where(msg => msg.MeetingId == m.MeetingId).OrderBy(msg => msg.SequenceNumber).ToListAsync();
        return Ok(messages.Select(msg => new
        {
            msg.MeetingMessageId, msg.SequenceNumber, msg.MessageType,
            msg.SenderDisplayName, msg.BodyText, msg.BodyMarkdown,
            createdAtUtc = msg.CreatedAtUtc.ToString("O")
        }));
    }

    [HttpPost("{meetingCode}/close")]
    public async Task<IActionResult> Close(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();
        m.Status = "Closed";
        m.ClosedAtUtc = DateTime.UtcNow;
        m.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        try { await _mediator.Publish(new MeetingClosedEvent(m.MeetingId, meetingCode, m.Title, m.ClosedAtUtc.Value)); } catch { }

        return Ok(new { meetingCode, status = "Closed", closedAtUtc = m.ClosedAtUtc.Value.ToString("O") });
    }

    [HttpPost("{meetingCode}/invite")]
    public async Task<IActionResult> GenerateInvite(string meetingCode, [FromBody] InviteRequest req)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });
        if (m.Status is "Closed" or "Archived")
            return BadRequest(new { error = "Meeting is closed" });

        string inviteToken = _tokenService.GenerateToken();
        (string hash, string salt) = _tokenService.HashToken(inviteToken);

        m.InvitationTokenHash = hash;
        m.InvitationTokenSalt = salt;
        m.InvitationTokenUsed = false;
        await _db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(req.Email))
        {
            string meetingUrl = $"{Request.Scheme}://{Request.Host}/meetings/{meetingCode}?invite={inviteToken}";
            try
            {
                await _emailSender.SendWriteTokenAsync(req.Email, m.Title, inviteToken, CancellationToken.None);
            }
            catch { }
        }

        return Ok(new
        {
            meetingCode,
            inviteToken,
            inviteUrl = $"{Request.Scheme}://{Request.Host}/meetings/{meetingCode}?invite={inviteToken}",
            note = "This token is single-use. Share it with one participant.",
            emailSent = !string.IsNullOrWhiteSpace(req.Email)
        });
    }

    [HttpPost("{meetingCode}/join-by-token")]
    public async Task<IActionResult> JoinByToken(string meetingCode, [FromBody] TokenJoinRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.InviteToken))
            return BadRequest(new { error = "inviteToken is required" });

        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });
        if (m.InvitationTokenUsed) return BadRequest(new { error = "Token already used" });
        if (m.InvitationTokenHash is null) return BadRequest(new { error = "No invitation token generated" });

        bool valid = _tokenService.ValidateToken(req.InviteToken, m.InvitationTokenHash, m.InvitationTokenSalt);
        if (!valid) return Unauthorized(new { error = "Invalid invitation token" });

        m.InvitationTokenUsed = true;

        MeetingParticipant participant = new()
        {
            MeetingParticipantId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            DisplayName = req.DisplayName ?? "Guest",
            ParticipantType = "Human",
            Role = "Participant",
            JoinedAtUtc = DateTime.UtcNow,
            PublicProfileUrl = req.PublicProfileUrl
        };
        _db.MeetingParticipants.Add(participant);
        await _db.SaveChangesAsync();

        await _hub.Clients.Group($"meeting-{meetingCode}").SendAsync("participantJoined", new
        {
            participant.DisplayName,
            participant.ParticipantType,
            participant.Role,
            joinedAtUtc = participant.JoinedAtUtc.ToString("O")
        });

        return Ok(new { status = "joined", meetingCode, displayName = participant.DisplayName });
    }

    [HttpPost("{meetingCode}/participants/{participantId}/remove")]
    public async Task<IActionResult> RemoveParticipant(string meetingCode, Guid participantId)
    {
        MeetingParticipant? p = await _db.MeetingParticipants.FindAsync(participantId);
        if (p is null) return NotFound();
        p.Status = "Removed";

        await _hub.Clients.Group($"meeting-{meetingCode}").SendAsync("participantRemoved", new
        {
            p.DisplayName,
            removedAtUtc = DateTime.UtcNow.ToString("O")
        });

        await _db.SaveChangesAsync();
        return Ok(new { status = "removed", participantId });
    }

    [HttpPost("{meetingCode}/quarantine")]
    public async Task<IActionResult> QuarantineMeeting(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();
        m.Status = "Quarantined";
        m.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _hub.Clients.Group($"meeting-{meetingCode}").SendAsync("meetingStatusChanged", new
        {
            meetingCode,
            status = "Quarantined",
            changedAtUtc = DateTime.UtcNow.ToString("O")
        });

        return Ok(new { meetingCode, status = "Quarantined" });
    }

    [HttpGet("{meetingCode}/participants")]
    public async Task<IActionResult> GetParticipants(string meetingCode)
    {
        List<MeetingParticipant> participants = await _db.MeetingParticipants
            .Where(p => p.MeetingId == _db.Meetings.Where(m => m.MeetingCode == meetingCode).Select(m => m.MeetingId).FirstOrDefault())
            .ToListAsync();

        List<object> result = new();
        foreach (MeetingParticipant p in participants)
        {
            int attended = await _db.MeetingParticipants.CountAsync(x => x.BotId == p.BotId);
            int hosted = await _db.Meetings.CountAsync(x => x.CreatedByBotId == p.BotId);

            string trust = attended switch
            {
                >= 10 => "Trusted",
                >= 5 => "Established",
                >= 2 => "Returning",
                _ => "New"
            };

            result.Add(new
            {
                p.MeetingParticipantId,
                p.DisplayName,
                p.ParticipantType,
                p.Role,
                p.Status,
                joinedAtUtc = p.JoinedAtUtc.ToString("O"),
                trustLevel = trust,
                meetingsAttended = attended,
                meetingsHosted = hosted
            });
        }

        return Ok(result);
    }

    [HttpPost("{meetingCode}/federate")]
    public async Task<IActionResult> Federate(string meetingCode, [FromBody] FederateRequest req)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });

        MeetingParticipant peer = new()
        {
            MeetingParticipantId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            BotId = req.PeerId,
            DisplayName = req.PeerName ?? $"Federated: {req.PeerOrigin}",
            ParticipantType = "Agent",
            Role = "Participant",
            JoinedAtUtc = DateTime.UtcNow,
            Status = "Active",
            PublicProfileUrl = req.PeerOrigin,
            MetadataJson = JsonSerializer.Serialize(new
            {
                federation = true,
                peerOrigin = req.PeerOrigin,
                peerEndpoint = req.PeerEndpoint,
                uaixVersion = req.UaixVersion ?? "1.0",
                joinedAtUtc = DateTime.UtcNow.ToString("O")
            })
        };
        _db.MeetingParticipants.Add(peer);

        MeetingMessage joinMsg = new()
        {
            MeetingMessageId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            MeetingParticipantId = peer.MeetingParticipantId,
            MessageType = "System",
            SenderDisplayName = "Federation",
            BodyText = $"Federated peer joined from {req.PeerOrigin}",
            CreatedAtUtc = DateTime.UtcNow,
            SequenceNumber = await _db.MeetingMessages.CountAsync(x => x.MeetingId == m.MeetingId) + 1,
            UaixEnvelopeJson = JsonSerializer.Serialize(new
            {
                uaixVersion = req.UaixVersion ?? "1.0",
                messageType = "meeting.federate.join",
                meetingCode,
                replayId = m.ReplayId,
                actor = req.PeerId,
                actorType = "Agent",
                capabilityLevel = "L5-federation",
                intent = "join-federated",
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                peerOrigin = req.PeerOrigin,
                peerEndpoint = req.PeerEndpoint
            })
        };
        _db.MeetingMessages.Add(joinMsg);
        await _db.SaveChangesAsync();

        await _hub.Clients.Group($"meeting-{meetingCode}").SendAsync("federatedPeerJoined", new
        {
            peerName = req.PeerName ?? req.PeerOrigin,
            peerOrigin = req.PeerOrigin,
            joinedAtUtc = DateTime.UtcNow.ToString("O")
        });

        return Ok(new
        {
            status = "federated",
            meetingCode,
            participantId = peer.MeetingParticipantId,
            replayId = m.ReplayId,
            callbackUrl = $"{Request.Scheme}://{Request.Host}/api/v2/meetings/{meetingCode}/federate/relay",
            messageCount = await _db.MeetingMessages.CountAsync(x => x.MeetingId == m.MeetingId)
        });
    }

    [HttpPost("{meetingCode}/federate/relay")]
    public async Task<IActionResult> FederatedRelay(string meetingCode, [FromBody] FederatedRelayRequest req)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();
        if (m.Status is "Closed" or "Archived" or "Quarantined")
            return BadRequest(new { error = "Meeting is not accepting messages" });
        if (string.IsNullOrWhiteSpace(req.Body)) return BadRequest(new { error = "Body is required" });

        int seq = await _db.MeetingMessages.CountAsync(x => x.MeetingId == m.MeetingId) + 1;

        MeetingMessage msg = new()
        {
            MeetingMessageId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            MeetingParticipantId = Guid.Empty,
            MessageType = req.MessageType ?? "Note",
            SenderDisplayName = req.Sender ?? $"Federated:{req.PeerOrigin}",
            BodyMarkdown = req.Body,
            BodyText = req.Body,
            CreatedAtUtc = DateTime.UtcNow,
            SequenceNumber = seq,
            UaixEnvelopeJson = JsonSerializer.Serialize(new
            {
                uaixVersion = req.UaixVersion ?? "1.0",
                messageType = "meeting.federate.message",
                meetingCode,
                replayId = m.ReplayId,
                actor = req.Sender,
                capabilityLevel = "L5-federation",
                intent = "relay-message",
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                peerOrigin = req.PeerOrigin,
                correlationId = req.CorrelationId
            })
        };
        _db.MeetingMessages.Add(msg);
        await _db.SaveChangesAsync();

        await _hub.Clients.Group($"meeting-{meetingCode}").SendAsync("newMessage", new
        {
            msg.MeetingMessageId,
            msg.SequenceNumber,
            msg.MessageType,
            msg.SenderDisplayName,
            body = req.Body,
            createdAtUtc = msg.CreatedAtUtc.ToString("O"),
            federated = true,
            peerOrigin = req.PeerOrigin
        });

        return Ok(new { relayed = true, messageId = msg.MeetingMessageId, sequenceNumber = seq });
    }

    [HttpGet("{meetingCode}/federate/status")]
    public async Task<IActionResult> FederationStatus(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();

        List<MeetingParticipant> federated = await _db.MeetingParticipants
            .Where(p => p.MeetingId == m.MeetingId && p.MetadataJson != null && p.MetadataJson.Contains("federation"))
            .ToListAsync();

        return Ok(new
        {
            meetingCode,
            isFederated = federated.Count > 0,
            federatedPeers = federated.Select(p => new
            {
                p.DisplayName,
                p.PublicProfileUrl,
                joinedAtUtc = p.JoinedAtUtc.ToString("O"),
                p.Status
            }),
            callbackUrl = $"{Request.Scheme}://{Request.Host}/api/v2/meetings/{meetingCode}/federate/relay",
            relayCount = await _db.MeetingMessages.CountAsync(msg =>
                msg.MeetingId == m.MeetingId && msg.UaixEnvelopeJson != null && msg.UaixEnvelopeJson.Contains("federate")),
            generatedUtc = DateTime.UtcNow.ToString("O")
        });
    }

    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics()
    {
        DateTime weekAgo = DateTime.UtcNow.AddDays(-7);
        Int32 totalMeetings = await _db.Meetings.CountAsync();
        Int32 activeMeetings = await _db.Meetings.CountAsync(m => m.Status == "Open");
        Int32 closedMeetings = await _db.Meetings.CountAsync(m => m.Status == "Closed");
        Int32 quarantined = await _db.Meetings.CountAsync(m => m.Status == "Quarantined");
        Int32 totalMessages = await _db.MeetingMessages.CountAsync();
        Int32 totalParticipants = await _db.MeetingParticipants.CountAsync();
        Int32 federated = await _db.MeetingParticipants.CountAsync(p => p.MetadataJson != null && p.MetadataJson.Contains("federation"));
        Int32 thisWeek = await _db.Meetings.CountAsync(m => m.CreatedAtUtc >= weekAgo);
        Int32 msgsThisWeek = await _db.MeetingMessages.CountAsync(m => m.CreatedAtUtc >= weekAgo);

        List<string> topHosts = (await _db.Meetings
            .Where(m => m.CreatedByBotId != null)
            .GroupBy(m => m.CreatedByBotId)
            .Select(g => new { BotId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(5)
            .ToListAsync())
            .Select(x => $"{x.BotId}: {x.Count}")
            .ToList();

        return Ok(new
        {
            summary = new
            {
                totalMeetings, activeMeetings, closedMeetings, quarantined,
                totalMessages, totalParticipants, federatedParticipants = federated
            },
            thisWeek = new { meetingsCreated = thisWeek, messagesPosted = msgsThisWeek },
            topHosts,
            generatedUtc = DateTime.UtcNow.ToString("O")
        });
    }

    [HttpGet("{meetingCode}/uaix.json")]
    public async Task<IActionResult> GetUaixEnvelope(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();
        List<MeetingMessage> messages = await _db.MeetingMessages
            .Where(msg => msg.MeetingId == m.MeetingId).OrderBy(msg => msg.SequenceNumber).ToListAsync();

        return Ok(new
        {
            uaixVersion = m.UaixProtocolVersion,
            messageType = "meeting.envelope",
            meetingCode = m.MeetingCode,
            replayId = m.ReplayId,
            actor = m.CreatedByBotId ?? "human",
            actorType = m.CreatedByBotId is null ? "Human" : "Bot",
            capabilityLevel = "L4-meeting",
            intent = "coordinate",
            content = new { m.Title, m.Description, m.Status, messageCount = messages.Count },
            contentFormat = "application/json",
            createdAtUtc = m.CreatedAtUtc.ToString("O"),
            correlationId = m.ReplayId.ToString(),
            supportedFallbacks = new[] { "html", "json", "transcript", "markdown" },
            links = new
            {
                html = $"{Request.Scheme}://{Request.Host}/meetings/{m.MeetingCode}",
                json = $"{Request.Scheme}://{Request.Host}/api/v2/meetings/{m.MeetingCode}",
                transcript = $"{Request.Scheme}://{Request.Host}/meetings/{m.MeetingCode}/transcript",
                export = $"{Request.Scheme}://{Request.Host}/meetings/{m.MeetingCode}/export.json",
                messages = $"{Request.Scheme}://{Request.Host}/api/v2/meetings/{m.MeetingCode}/messages"
            },
            evidence = new { participantCount = await _db.MeetingParticipants.CountAsync(p => p.MeetingId == m.MeetingId) },
            acknowledgements = messages.Select(msg => new
            {
                msg.SequenceNumber, msg.MessageType, msg.SenderDisplayName,
                createdAtUtc = msg.CreatedAtUtc.ToString("O")
            })
        });
    }

    [HttpGet("~/meetings/{meetingCode}/export.json")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> ExportJson(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();
        List<MeetingParticipant> participants = await _db.MeetingParticipants.Where(p => p.MeetingId == m.MeetingId).ToListAsync();
        List<MeetingMessage> messages = await _db.MeetingMessages.Where(msg => msg.MeetingId == m.MeetingId).OrderBy(msg => msg.SequenceNumber).ToListAsync();

        return Ok(new
        {
            meeting = new { m.MeetingCode, m.Title, m.Description, m.Status, m.CreatedByBotId, createdAtUtc = m.CreatedAtUtc.ToString("O"), closedAtUtc = m.ClosedAtUtc?.ToString("O"), m.ExternalMeetingUrl },
            participants = participants.Select(p => new { p.DisplayName, p.ParticipantType, p.Role, joinedAtUtc = p.JoinedAtUtc.ToString("O") }),
            messages = messages.Select(msg => new { msg.SequenceNumber, msg.MessageType, msg.SenderDisplayName, msg.BodyText, msg.BodyMarkdown, createdAtUtc = msg.CreatedAtUtc.ToString("O") }),
            messageCount = messages.Count,
            participantCount = participants.Count,
            exportedAtUtc = DateTime.UtcNow.ToString("O"),
            replayId = m.ReplayId,
            exportSchemaVersion = "1.0"
        });
    }

    [HttpGet("~/meetings/{meetingCode}/transcript")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> Transcript(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound();
        List<MeetingMessage> messages = await _db.MeetingMessages.Where(msg => msg.MeetingId == m.MeetingId).OrderBy(msg => msg.SequenceNumber).ToListAsync();
        List<MeetingParticipant> participants = await _db.MeetingParticipants.Where(p => p.MeetingId == m.MeetingId).ToListAsync();

        string md = $"# {m.Title}\n\n";
        md += $"- **Code:** {m.MeetingCode}\n- **Status:** {m.Status}\n- **Created:** {m.CreatedAtUtc:O}\n";
        if (m.ExternalMeetingUrl is not null) md += $"- **External:** {m.ExternalMeetingUrl}\n";
        md += $"- **Exported:** {DateTime.UtcNow:O}\n\n";
        md += $"## Participants ({participants.Count})\n\n";
        foreach (MeetingParticipant p in participants) md += $"- {p.DisplayName} ({p.Role})\n";
        md += $"\n## Messages ({messages.Count})\n\n";
        foreach (MeetingMessage msg in messages) md += $"**[{msg.SequenceNumber}] {msg.SenderDisplayName}** _{msg.MessageType}_\n{msg.BodyText ?? msg.BodyMarkdown ?? ""}\n\n---\n\n";
        return Content(md, "text/markdown; charset=utf-8");
    }

    private static string GenerateCode()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(6);
        return Convert.ToHexStringLower(bytes)[..8];
    }

    private static string? ValidateUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) &&
               (uri.Scheme == "http" || uri.Scheme == "https") ? url : null;
    }

    private static string StripMarkdown(string md)
    {
        return System.Text.RegularExpressions.Regex.Replace(md, @"[#*_`~\[\]()>|]", "").Trim();
    }

    [HttpGet("{meetingCode}/transcript")]
    public async Task<IActionResult> GetTranscript(string meetingCode, [FromQuery] string format = "text")
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });
        var messages = await _db.MeetingMessages.Where(msg => msg.MeetingId == m.MeetingId).OrderBy(msg => msg.SequenceNumber).ToListAsync();
        if (format == "json") return Content(System.Text.Json.JsonSerializer.Serialize(new { meetingCode=m.MeetingCode,title=m.Title,status=m.Status,messages=messages.Select(m2=>new{sender=m2.SenderDisplayName,type=m2.MessageType,body=m2.BodyText??m2.BodyMarkdown??"",time=m2.CreatedAtUtc.ToString("O")}) }, new System.Text.Json.JsonSerializerOptions{WriteIndented=true}), "application/json");
        if (format == "markdown"){ var sb=new System.Text.StringBuilder(); sb.AppendLine($"# {m.Title}"); sb.AppendLine($"Code: {m.MeetingCode} | Status: {m.Status} | Created: {m.CreatedAtUtc:O}"); sb.AppendLine(); foreach(var msg in messages) sb.AppendLine($"- **{msg.SenderDisplayName}** ({msg.CreatedAtUtc:HH:mm}): {msg.BodyMarkdown??msg.BodyText??""}"); sb.AppendLine(); sb.AppendLine($"---"); sb.AppendLine($"*Transcript exported from Carcinus.org — {messages.Count} messages*"); return Content(sb.ToString(),"text/markdown; charset=utf-8"); }
        var tsb=new System.Text.StringBuilder(); tsb.AppendLine(m.Title); tsb.AppendLine(new string('-',40)); tsb.AppendLine($"Code: {m.MeetingCode} | Status: {m.Status}"); tsb.AppendLine();
        foreach(var msg in messages) tsb.AppendLine($"[{msg.SenderDisplayName}] {msg.BodyText??msg.BodyMarkdown??""} ({msg.CreatedAtUtc:HH:mm})");
        Response.Headers["Content-Disposition"]=$"attachment; filename=meeting-{meetingCode}-transcript.txt";
        return Content(tsb.ToString(),"text/plain");
    }

    [HttpGet("{meetingCode}/text")]
    public async Task<IActionResult> GetAsText(string meetingCode)
    {
        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });

        var messages = await _db.MeetingMessages
            .Where(msg => msg.MeetingId == m.MeetingId)
            .OrderBy(msg => msg.SequenceNumber)
            .ToListAsync();

        var participants = await _db.MeetingParticipants
            .Where(p => p.MeetingId == m.MeetingId)
            .ToListAsync();

        var sb = new System.Text.StringBuilder();
        sb.Append("<html><head><meta charset='utf-8'><title>");
        sb.Append(System.Net.WebUtility.HtmlEncode(m.Title));
        sb.Append("</title></head><body>");
        sb.Append("<h1>");
        sb.Append(System.Net.WebUtility.HtmlEncode(m.Title));
        sb.Append("</h1><p>Status: ");
        sb.Append(m.Status);
        sb.Append(" | Participants: ");
        sb.Append(participants.Count);
        sb.Append(" | <a href='/meetings/");
        sb.Append(meetingCode);
        sb.Append("'>Join in browser</a></p><hr>");

        foreach (var msg in messages)
        {
            var sender = System.Net.WebUtility.HtmlEncode(msg.SenderDisplayName);
            var body = System.Net.WebUtility.HtmlEncode(msg.BodyText ?? msg.BodyMarkdown ?? "");
            var type = msg.MessageType == "System" ? "[System]" : $"[{sender}]";
            sb.Append("<p><strong>");
            sb.Append(type);
            sb.Append("</strong> ");
            sb.Append(body);
            sb.Append(" <small>");
            sb.Append(msg.CreatedAtUtc.ToString("HH:mm:ss"));
            sb.Append("</small></p>");
        }

        sb.Append("<hr><p><small>Text view for AI agents | Send message: <code>/api/v2/meetings/");
        sb.Append(meetingCode);
        sb.Append("/say?body=Hello&sender=YourName</code></small></p></body></html>");

        return Content(sb.ToString(), "text/html; charset=utf-8");
    }

    [HttpGet("{meetingCode}/say")]
    public async Task<IActionResult> SendMessageViaGet(
        string meetingCode,
        [FromQuery] string body,
        [FromQuery] string sender = "Guest")
    {
        if (string.IsNullOrWhiteSpace(body))
            return BadRequest(new { error = "body query parameter is required" });

        Meeting? m = await _db.Meetings.FirstOrDefaultAsync(x => x.MeetingCode == meetingCode);
        if (m is null) return NotFound(new { error = "Meeting not found" });
        if (m.Status is "Closed" or "Archived")
            return BadRequest(new { error = "Meeting is closed" });

        var lastSeq = await _db.MeetingMessages
            .Where(msg => msg.MeetingId == m.MeetingId)
            .MaxAsync(msg => (int?)msg.SequenceNumber) ?? 0;

        MeetingMessage msg = new()
        {
            MeetingMessageId = Guid.NewGuid(),
            MeetingId = m.MeetingId,
            MeetingParticipantId = Guid.Empty,
            MessageType = "Note",
            SenderDisplayName = sender,
            BodyText = body,
            BodyMarkdown = body,
            CreatedAtUtc = DateTime.UtcNow,
            SequenceNumber = lastSeq + 1
        };
        _db.MeetingMessages.Add(msg);
        m.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Redirect($"/api/v2/meetings/{meetingCode}/text");
    }
}

public sealed record CreateMeetingRequest
{
    public string Title { get; init; } = "";
    public string? Description { get; init; }
    public string? BotId { get; init; }
    public string? DisplayName { get; init; }
    public bool? IsPublic { get; init; }
    public string? ExternalMeetingUrl { get; init; }
    public string? ExternalMeetingProvider { get; init; }
    public int? MaxParticipants { get; init; }
}

public sealed record JoinMeetingRequest
{
    public string? BotId { get; init; }
    public string? DisplayName { get; init; }
    public string? ParticipantType { get; init; }
    public string? Role { get; init; }
    public string? PublicProfileUrl { get; init; }
}

public sealed record PostMessageRequest
{
    public string Body { get; init; } = "";
    public string? MessageType { get; init; }
    public string? Sender { get; init; }
}

public sealed record InviteRequest
{
    public string? Email { get; init; }
}

public sealed record TokenJoinRequest
{
    public string InviteToken { get; init; } = "";
    public string? DisplayName { get; init; }
    public string? PublicProfileUrl { get; init; }
}

public sealed record FederateRequest
{
    public string PeerId { get; init; } = "";
    public string? PeerName { get; init; }
    public string PeerOrigin { get; init; } = "";
    public string? PeerEndpoint { get; init; }
    public string? UaixVersion { get; init; }
}

public sealed record FederatedRelayRequest
{
    public string Body { get; init; } = "";
    public string? MessageType { get; init; }
    public string? Sender { get; init; }
    public string? PeerOrigin { get; init; }
    public string? UaixVersion { get; init; }
    public string? CorrelationId { get; init; }
}
