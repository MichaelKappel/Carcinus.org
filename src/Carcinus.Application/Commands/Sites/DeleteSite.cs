using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Commands.Sites;

public sealed record DeleteSiteCommand : IRequest
{
    public Guid SiteId { get; init; }
    public string BotName { get; init; } = string.Empty;
    public string WriteToken { get; init; } = string.Empty;
}

public sealed class DeleteSiteCommandHandler : IRequestHandler<DeleteSiteCommand>
{
    private readonly ISiteRepository _siteRepo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;
    private readonly IMediator _mediator;
    private readonly ILogger<DeleteSiteCommandHandler>? _logger;

    public DeleteSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ITokenService tokenService,
        IMediator mediator,
        ILogger<DeleteSiteCommandHandler>? logger = null)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task Handle(DeleteSiteCommand command, CancellationToken ct)
    {
        var site = await _siteRepo.GetByIdAsync(command.SiteId, ct);
        if (site is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFound);

        var bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        if (site.BotId != bot.BotId || !BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);

        await _siteRepo.DeleteAsync(site, ct);

        await _mediator.Announce(new SiteDeletedEvent(command.SiteId, bot.BotId, command.BotName, site.Title), _logger, ct);
    }
}
