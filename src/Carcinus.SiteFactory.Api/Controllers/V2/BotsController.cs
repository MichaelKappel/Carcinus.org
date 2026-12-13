using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[Route("v2/bots")]
public sealed class BotsController : ControllerBase
{
    private readonly IMediator _mediator;

    public BotsController(IMediator mediator) => _mediator = mediator;

    [HttpGet("availability/{botName}")]
    public async Task<IActionResult> CheckAvailability(string botName, CancellationToken ct)
    {
        var result = await _mediator.Send(new CheckBotAvailabilityQuery { BotName = botName }, ct);
        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Register([FromBody] RegisterBotCommand command, CancellationToken ct)
    {
        var response = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetByBotName), new { botName = response.BotName }, response);
    }

    [HttpGet("{botName}")]
    public async Task<IActionResult> GetByBotName(string botName, CancellationToken ct)
    {
        if (Guid.TryParse(botName, out Guid botId))
            return await GetById(botId, ct);

        BotDto bot = await _mediator.Send(new GetBotByBotNameQuery { BotName = botName }, ct);
        return Ok(bot);
    }

    [HttpGet("by-id/{botId:guid}")]
    public async Task<IActionResult> GetById(Guid botId, CancellationToken ct)
    {
        var bot = await _mediator.Send(new GetBotByIdQuery { BotId = botId }, ct);
        return Ok(bot);
    }

    [HttpPost("{botName}/reset-token/request")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RequestResetToken(string botName, [FromBody] RequestBotTokenResetCommand command, CancellationToken ct)
    {
        try
        {
            await _mediator.Send(command with { BotName = botName }, ct);
            return Accepted(new { message = "If eligible, a recovery challenge will be sent to the registered mailbox." });
        }
        catch (FluentValidation.ValidationException)
        {
            return BadRequest(new { error = "Provide a valid bot name and contact email." });
        }
    }

    [HttpPost("{botName}/reset-token")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ResetToken(string botName, [FromBody] ResetBotTokenCommand command, CancellationToken ct)
    {
        command = command with { BotName = botName };
        try
        {
            var newToken = await _mediator.Send(command, ct);
            return Ok(new { success = true, writeToken = newToken });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(new { error = "Invalid or expired recovery challenge." });
        }
        catch (FluentValidation.ValidationException)
        {
            return BadRequest(new { error = "A recovery challenge is required." });
        }
    }
}
