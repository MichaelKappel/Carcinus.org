using Carcinus.Infrastructure.Collaboration;
using Carcinus.Application.Security;
using Carcinus.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Carcinus.Domain.Entities;

namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route("v2/bots/{botName}/webhooks")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WebhooksController(IWebhookRepository repo, IBotRepository bots, ITokenService tokens) : ControllerBase
{
    private string? Token => Request.Headers["X-Site-Token"].Count == 1 ? Request.Headers["X-Site-Token"].ToString() : null;
    [HttpGet] [HttpHead]
    public async Task<IActionResult> List(string botName, CancellationToken ct, int offset = 0, int limit = 20)
    {
        Bot bot = await BotOwnerAccess.RequireAsync(bots, tokens, botName, Token, ct);
        MeetingService.CheckPage(offset, limit);
        List<WebhookSubscription> subs = await repo.GetByBotIdAsync(bot.BotId, offset, limit, ct);
        return Ok(subs.Select(s => new { s.WebhookId, events = s.GetEventArray(), IsActive = false, deliveryStatus = "blocked", s.CreatedUtc }).ToArray());
    }
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(string botName, Guid id, CancellationToken ct)
    {
        Bot bot = await BotOwnerAccess.RequireAsync(bots, tokens, botName, Token, ct);
        WebhookSubscription? sub = await repo.GetByIdAsync(id, ct); if (sub == null || sub.BotId != bot.BotId) return NotFound();
        await repo.DeleteAsync(id, ct); return NoContent();
    }
}
