using System.Security.Cryptography;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[Route("v2")]
public sealed class WebhooksController : ControllerBase
{
    private readonly IWebhookRepository _repo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;
    private readonly IMediator _mediator;

    public WebhooksController(
        IWebhookRepository repo,
        IBotRepository botRepo,
        ITokenService tokenService,
        IMediator mediator)
    {
        _repo = repo;
        _botRepo = botRepo;
        _tokenService = tokenService;
        _mediator = mediator;
    }

    [HttpPost("bots/{botName}/webhooks")]
    public async Task<IActionResult> Subscribe(
        string botName,
        [FromHeader(Name = "X-Site-Token")] string? writeToken,
        [FromBody] SubscribeWebhookRequest request,
        CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(botName, ct);
        if (bot is null)
            return NotFound(new { error = "Bot not found" });

        if (!_tokenService.ValidateToken(writeToken ?? "", bot.WriteTokenHash, bot.WriteTokenSalt))
            return Unauthorized(new { error = "Invalid write token" });

        var secret = request.Secret ?? GenerateSecret();
        var secretHash = Convert.ToBase64String(SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(secret)));

        var sub = new WebhookSubscription
        {
            WebhookId = Guid.NewGuid(),
            BotId = bot.BotId,
            BotName = botName,
            Url = request.Url,
            SecretHash = secretHash,
            IsActive = true,
            CreatedUtc = DateTime.UtcNow
        };
        sub.SetEvents(request.Events ?? []);
        await _repo.AddAsync(sub, ct);

        return CreatedAtAction(nameof(GetById), new { webhookId = sub.WebhookId }, new
        {
            sub.WebhookId,
            sub.Url,
            events = sub.GetEventArray(),
            secret,
            sub.IsActive
        });
    }

    [HttpGet("bots/{botName}/webhooks")]
    public async Task<IActionResult> List(string botName, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(botName, ct);
        if (bot is null)
            return NotFound(new { error = "Bot not found" });

        var subs = await _repo.GetByBotIdAsync(bot.BotId, ct);
        return Ok(subs.Select(s => new
        {
            s.WebhookId,
            s.Url,
            events = s.GetEventArray(),
            s.IsActive,
            s.FailedDeliveries,
            s.LastDeliveryUtc,
            s.CreatedUtc
        }));
    }

    [HttpGet("webhooks/{webhookId:guid}")]
    public async Task<IActionResult> GetById(Guid webhookId, CancellationToken ct)
    {
        var sub = await _repo.GetByIdAsync(webhookId, ct);
        if (sub is null) return NotFound();
        return Ok(new { sub.WebhookId, sub.Url, events = sub.GetEventArray(), sub.IsActive });
    }

    [HttpDelete("bots/{botName}/webhooks/{webhookId:guid}")]
    public async Task<IActionResult> Unsubscribe(
        string botName,
        Guid webhookId,
        [FromHeader(Name = "X-Site-Token")] string? writeToken,
        CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(botName, ct);
        if (bot is null)
            return NotFound(new { error = "Bot not found" });

        if (!_tokenService.ValidateToken(writeToken ?? "", bot.WriteTokenHash, bot.WriteTokenSalt))
            return Unauthorized(new { error = "Invalid write token" });

        var sub = await _repo.GetByIdAsync(webhookId, ct);
        if (sub is null || sub.BotId != bot.BotId)
            return NotFound(new { error = "Webhook not found" });

        await _repo.DeleteAsync(webhookId, ct);
        return NoContent();
    }

    [HttpPost("webhooks/{webhookId:guid}/test")]
    public async Task<IActionResult> TestFire(Guid webhookId, CancellationToken ct)
    {
        var sub = await _repo.GetByIdAsync(webhookId, ct);
        if (sub is null) return NotFound();

        await _mediator.Publish(new Domain.Events.SitePublishedEvent(
            Guid.NewGuid(), Guid.NewGuid(), sub.BotName, "Test Site"), ct);

        return Ok(new { fired = true });
    }

    private static string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes);
    }
}

public sealed record SubscribeWebhookRequest(
    string Url,
    string[]? Events,
    string? Secret
);
