using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Commands.Sites;

public sealed record PublishSiteCommand : IRequest<string>
{
    public Guid SiteId { get; init; }
    public string BotName { get; init; } = string.Empty;
    public string WriteToken { get; init; } = string.Empty;
}

public sealed class PublishSiteCommandHandler
    : IRequestHandler<PublishSiteCommand, string>
{
    private readonly ISiteRepository _siteRepo;
    private readonly IBotRepository _botRepo;
    private readonly ISitePublisher _publisher;
    private readonly ITokenService _tokenService;
    private readonly IMediator _mediator;
    private readonly ILogger<PublishSiteCommandHandler>? _logger;

    public PublishSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ISitePublisher publisher,
        ITokenService tokenService,
        IMediator mediator,
        ILogger<PublishSiteCommandHandler>? logger = null)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _publisher = publisher;
        _tokenService = tokenService;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<string> Handle(PublishSiteCommand command, CancellationToken ct)
    {
        var site = await _siteRepo.GetByIdAsync(command.SiteId, ct);
        if (site is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFound);

        var bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        if (site.BotId != bot.BotId || !BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);

        var outputPath = await _publisher.PublishAsync(site, command.BotName, ct);

        site.IsPublished = true;
        site.UpdatedUtc = DateTime.UtcNow;
        await _siteRepo.UpdateAsync(site, ct);

        await _mediator.Announce(new SitePublishedEvent(site.SiteId, site.BotId, command.BotName, site.Title), _logger, ct);

        return outputPath;
    }
}
