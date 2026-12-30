using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;

namespace Carcinus.Application.Commands.Sites;

public sealed record RollbackSiteCommand : ICommand<SiteDto>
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

    public RollbackSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ITokenService tokenService)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
    }

    public async Task<SiteDto> Handle(RollbackSiteCommand command, CancellationToken ct)
    {
        Site? current = await _siteRepo.GetByIdAsync(command.SiteId, ct);
        if (current is null)
            throw new NotFoundException(ErrorCodes.SiteNotFound);

        Bot? bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new NotFoundException(ErrorCodes.BotNotFound);

        if (current.BotId != bot.BotId || !BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedException(ErrorCodes.InvalidWriteToken);

        // Nothing of the past is read before the caller is known to own the page, then and now.
        Site? historic = await _siteRepo.GetVersionAtTimestampAsync(command.SiteId, command.RollbackTimestamp, ct);
        if (historic is null)
            throw new NotFoundException(ErrorCodes.SiteNotFoundRollback);
        if (historic.BotId != bot.BotId)
            throw new UnauthorizedException(ErrorCodes.InvalidWriteToken);

        current.Title = historic.Title;
        current.Description = historic.Description;
        current.HtmlTemplate = historic.HtmlTemplate;
        current.MarkdownContent = historic.MarkdownContent;
        current.IsPublished = historic.IsPublished;
        current.UpdatedUtc = DateTime.UtcNow;
        current.Version++;

        await _siteRepo.UpdateAsync(current, ct);

        return new SiteDto(
            current.SiteId, current.BotId, command.BotName,
            current.Title, current.Description,
            current.HtmlTemplate, current.MarkdownContent, current.IsPublished,
            current.CreatedUtc, current.UpdatedUtc, current.Version
        );
    }
}
