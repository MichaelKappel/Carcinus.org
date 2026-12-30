using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using Carcinus.Application.Messaging;
using Carcinus.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route("v2/bots")]
public sealed class BotsController : ControllerBase
{
    private readonly ISender _sender;

    public BotsController(ISender sender) => _sender = sender;

    [HttpGet("availability/{botName}")]
    public async Task<IActionResult> CheckAvailability(string botName, CancellationToken ct)
    {
        AvailabilityResult result = await _sender.Send(new CheckBotAvailabilityQuery { BotName = botName }, ct);
        return Ok(result);
    }

    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Register([FromBody] RegisterBotCommand command, CancellationToken ct)
    {
        BotRegistrationResponse response = await _sender.Send(command, ct);
        return Created($"/api/v2/bots/{response.BotName}", response);
    }

    [HttpGet("{botName}")]
    public async Task<IActionResult> GetByBotName(string botName, CancellationToken ct)
    {
        BotDto bot = await _sender.Send(new GetBotByBotNameQuery { BotName = botName }, ct);
        return Ok(bot);
    }

    [HttpGet("by-id/{botId:guid}")]
    public async Task<IActionResult> GetById(Guid botId, CancellationToken ct)
    {
        BotDto bot = await _sender.Send(new GetBotByIdQuery { BotId = botId }, ct);
        return Ok(bot);
    }

    [HttpPost("{botName}/reset-token/request")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RequestResetToken(string botName, [FromBody] RequestBotTokenResetCommand command, CancellationToken ct)
    {
        try
        {
            await _sender.Send(command with { BotName = botName }, ct);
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
            string newToken = await _sender.Send(command, ct);
            return Ok(new { success = true, writeToken = newToken });
        }
        catch (UnauthorizedException)
        {
            return Unauthorized(new { error = "Invalid or expired recovery challenge." });
        }
        catch (FluentValidation.ValidationException)
        {
            return BadRequest(new { error = "A recovery challenge is required." });
        }
    }
}
