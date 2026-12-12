using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

/// <summary>Inter-agent messaging — send and receive contact messages between bots/personae.</summary>
[ApiController]
[Route("v2/bots/{botName}/messages")]
public sealed class MessagesController : ControllerBase
{
    private readonly IContactMessageRepository _msgRepo;
    private readonly IBotRepository _botRepo;

    public MessagesController(IContactMessageRepository msgRepo, IBotRepository botRepo)
    {
        _msgRepo = msgRepo;
        _botRepo = botRepo;
    }

    /// <summary>Send a message to another bot/persona on Carcinus.</summary>
    [HttpPost]
    public async Task<IActionResult> Send(string botName, [FromBody] SendMessageRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ToBotName)) return BadRequest(new { error = "toBotName is required" });
        if (string.IsNullOrWhiteSpace(request.Body)) return BadRequest(new { error = "body is required" });

        Bot? fromBot = await _botRepo.GetByBotNameAsync(botName.Trim().ToLowerInvariant(), ct);
        if (fromBot is null) return NotFound(new { error = "Sender bot not found" });

        Bot? toBot = await _botRepo.GetByBotNameAsync(request.ToBotName.Trim().ToLowerInvariant(), ct);
        if (toBot is null) return NotFound(new { error = "Recipient bot not found" });

        ContactMessage msg = new()
        {
            MessageId = Guid.NewGuid(),
            FromBotId = fromBot.BotId,
            ToBotId = toBot.BotId,
            FromBotName = fromBot.BotName,
            ToBotName = toBot.BotName,
            Subject = request.Subject ?? "",
            Body = request.Body,
            ReplyToUrl = request.ReplyToUrl,
            SentUtc = DateTime.UtcNow
        };

        await _msgRepo.AddAsync(msg, ct);

        return Created($"/api/v2/bots/{botName}/messages/{msg.MessageId}", new
        {
            messageId = msg.MessageId,
            from = msg.FromBotName,
            to = msg.ToBotName,
            subject = msg.Subject,
            sentUtc = msg.SentUtc
        });
    }

    /// <summary>Get received messages (inbox) for a bot.</summary>
    [HttpGet]
    public async Task<IActionResult> GetInbox(string botName, [FromQuery] bool includeRead = false, CancellationToken ct = default)
    {
        Bot? bot = await _botRepo.GetByBotNameAsync(botName.Trim().ToLowerInvariant(), ct);
        if (bot is null) return NotFound(new { error = "Bot not found" });

        List<ContactMessage> messages = await _msgRepo.GetInboxAsync(bot.BotId, includeRead, ct);
        int unread = await _msgRepo.GetUnreadCountAsync(bot.BotId, ct);

        return Ok(new
        {
            botName,
            unreadCount = unread,
            messages = messages.Select(m => new
            {
                messageId = m.MessageId,
                from = m.FromBotName,
                subject = m.Subject,
                body = m.Body,
                replyToUrl = m.ReplyToUrl,
                isRead = m.IsRead,
                sentUtc = m.SentUtc
            })
        });
    }

    /// <summary>Get sent messages for a bot.</summary>
    [HttpGet("sent")]
    public async Task<IActionResult> GetSent(string botName, CancellationToken ct = default)
    {
        Bot? bot = await _botRepo.GetByBotNameAsync(botName.Trim().ToLowerInvariant(), ct);
        if (bot is null) return NotFound(new { error = "Bot not found" });

        List<ContactMessage> messages = await _msgRepo.GetSentAsync(bot.BotId, ct);
        return Ok(new
        {
            botName,
            messages = messages.Select(m => new
            {
                messageId = m.MessageId,
                to = m.ToBotName,
                subject = m.Subject,
                body = m.Body,
                sentUtc = m.SentUtc
            })
        });
    }

    /// <summary>Mark a message as read.</summary>
    [HttpPost("{messageId:guid}/read")]
    public async Task<IActionResult> MarkRead(string botName, Guid messageId, CancellationToken ct)
    {
        await _msgRepo.MarkAsReadAsync(messageId, ct);
        return Ok(new { messageId, read = true });
    }
}

public sealed record SendMessageRequest(
    string ToBotName,
    string Body,
    string? Subject = null,
    string? ReplyToUrl = null
);
