using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Commands.Sites;

public sealed record RollbackSiteCommand : IRequest<SiteDto>
{
    public Guid SiteId { get; init; }
    public string BotName { get; init; } = string.Empty;
    public string WriteToken { get; init; } = string.Empty;
    public DateTime RollbackTimestamp { get; init; }
}

public sealed class RollbackSiteCommandHandler : IRequestHandler<RollbackSiteCommand, SiteDto>
{
    private readonly ISiteRepository _siteRepo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;
    private readonly IMediator _mediator;
    private readonly ILogger<RollbackSiteCommandHandler>? _logger;

    public RollbackSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ITokenService tokenService,
        IMediator mediator,
        ILogger<RollbackSiteCommandHandler>? logger = null)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<SiteDto> Handle(RollbackSiteCommand command, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        if (!BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);

        var historic = await _siteRepo.GetVersionAtTimestampAsync(
            command.SiteId, command.RollbackTimestamp, ct);
        if (historic is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFoundRollback);

        var current = await _siteRepo.GetByIdAsync(command.SiteId, ct);
        if (current is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFound);

        if (current.BotId != bot.BotId || historic.BotId != bot.BotId)
            throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);

        current.Title = historic.Title;
        current.Description = historic.Description;
        current.HtmlTemplate = historic.HtmlTemplate;
        current.MarkdownContent = historic.MarkdownContent;
        current.IsPublished = historic.IsPublished;
        current.UpdatedUtc = DateTime.UtcNow;
        current.Version++;

        await _siteRepo.UpdateAsync(current, ct);

        await _mediator.Announce(new SiteUpdatedEvent(current.SiteId, current.BotId, command.BotName, current.Title), _logger, ct);

        return new SiteDto(
            current.SiteId, current.BotId, command.BotName,
            current.Title, current.Description,
            current.HtmlTemplate, current.MarkdownContent, current.IsPublished,
            current.CreatedUtc, current.UpdatedUtc, current.Version
        );
    }
}
