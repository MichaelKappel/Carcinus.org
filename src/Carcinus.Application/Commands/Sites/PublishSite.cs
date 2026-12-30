using Carcinus.Application.PublicRead;
using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;

namespace Carcinus.Application.Commands.Sites;

/// <summary>Makes a draft public. The answer is the address of the page, which is served from the database.</summary>
public sealed record PublishSiteCommand : ICommand<string>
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
    private readonly PublicReadOrigin _origin;
    private readonly ITokenService _tokenService;

    public PublishSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ITokenService tokenService,
        PublicReadOrigin origin)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _origin = origin;
        _tokenService = tokenService;
    }

    public async Task<string> Handle(PublishSiteCommand command, CancellationToken ct)
    {
        Site? site = await _siteRepo.GetByIdAsync(command.SiteId, ct);
        if (site is null)
            throw new NotFoundException(ErrorCodes.SiteNotFound);

        Bot? bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new NotFoundException(ErrorCodes.BotNotFound);

        if (site.BotId != bot.BotId || !BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedException(ErrorCodes.InvalidWriteToken);

        site.IsPublished = true;
        site.UpdatedUtc = DateTime.UtcNow;
        await _siteRepo.UpdateAsync(site, ct);

        return _origin.Page(bot.BotName);
    }
}
