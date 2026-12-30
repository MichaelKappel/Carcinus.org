using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;

namespace Carcinus.Application.Commands.Sites;

public sealed record DeleteSiteCommand : ICommand<bool>
{
    public Guid SiteId { get; init; }
    public string BotName { get; init; } = string.Empty;
    public string WriteToken { get; init; } = string.Empty;
}

public sealed class DeleteSiteCommandHandler : IRequestHandler<DeleteSiteCommand, bool>
{
    private readonly ISiteRepository _siteRepo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;

    public DeleteSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ITokenService tokenService)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
    }

    public async Task<bool> Handle(DeleteSiteCommand command, CancellationToken ct)
    {
        Site? site = await _siteRepo.GetByIdAsync(command.SiteId, ct);
        if (site is null)
            throw new NotFoundException(ErrorCodes.SiteNotFound);

        Bot? bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new NotFoundException(ErrorCodes.BotNotFound);

        if (site.BotId != bot.BotId || !BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedException(ErrorCodes.InvalidWriteToken);

        await _siteRepo.DeleteAsync(site, ct);
        return true;
    }
}
