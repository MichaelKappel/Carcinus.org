using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Carcinus.Application.Commands.Sites;

public sealed record CreateSiteCommand : IRequest<SiteDto>
{
    public string BotName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string HtmlTemplate { get; init; } = string.Empty;
    public string? MarkdownContent { get; init; }
    public string WriteToken { get; init; } = string.Empty;
}

public sealed class CreateSiteCommandHandler
    : IRequestHandler<CreateSiteCommand, SiteDto>
{
    private readonly ISiteRepository _siteRepo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;
    private readonly IMediator _mediator;
    private readonly ILogger<CreateSiteCommandHandler>? _logger;

    public CreateSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ITokenService tokenService,
        IMediator mediator,
        ILogger<CreateSiteCommandHandler>? logger = null)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<SiteDto> Handle(CreateSiteCommand command, CancellationToken ct)
    {
        var bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        if (!BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);

        // Best-effort preflight; concurrent creation still requires a verified database constraint/transaction.
        if (await _siteRepo.HasCurrentSiteAsync(bot.BotId, ct))
            throw new InvalidOperationException("current_site_exists");

        var site = new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = bot.BotId,
            Title = command.Title,
            Description = command.Description,
            HtmlTemplate = command.HtmlTemplate,
            MarkdownContent = command.MarkdownContent,
            IsPublished = false,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };

        await _siteRepo.AddAsync(site, ct);

        await _mediator.Announce(new SiteCreatedEvent(site.SiteId, site.BotId, command.BotName, site.Title), _logger, ct);

        return MapToDto(site, bot.BotName);
    }

    private static SiteDto MapToDto(Site site, string botName) => new(
        site.SiteId,
        site.BotId,
        botName,
        site.Title,
        site.Description,
        site.HtmlTemplate,
        site.MarkdownContent,
        site.IsPublished,
        site.CreatedUtc,
        site.UpdatedUtc,
        site.Version
    );
}
