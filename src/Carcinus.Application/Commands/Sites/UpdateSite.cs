using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;

namespace Carcinus.Application.Commands.Sites;

public sealed record UpdateSiteCommand : ICommand<SiteDto>
{
    public Guid SiteId { get; init; }
    public string BotName { get; init; } = string.Empty;
    public string WriteToken { get; init; } = string.Empty;
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? HtmlTemplate { get; init; }
    public string? MarkdownContent { get; init; }
    public bool? IsPublished { get; init; }
}

public sealed class UpdateSiteCommandHandler
    : IRequestHandler<UpdateSiteCommand, SiteDto>
{
    private readonly ISiteRepository _siteRepo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;

    public UpdateSiteCommandHandler(
        ISiteRepository siteRepo,
        IBotRepository botRepo,
        ITokenService tokenService)
    {
        _siteRepo = siteRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
    }

    public async Task<SiteDto> Handle(UpdateSiteCommand command, CancellationToken ct)
    {
        Site? site = await _siteRepo.GetByIdAsync(command.SiteId, ct);
        if (site is null)
            throw new NotFoundException(ErrorCodes.SiteNotFound);

        Bot? bot = await _botRepo.GetByBotNameAsync(command.BotName, ct);
        if (bot is null)
            throw new NotFoundException(ErrorCodes.BotNotFound);

        if (site.BotId != bot.BotId || !BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedException(ErrorCodes.InvalidWriteToken);

        if (command.Title is not null) site.Title = command.Title;
        if (command.Description is not null) site.Description = command.Description;
        if (command.HtmlTemplate is not null) site.HtmlTemplate = command.HtmlTemplate;
        if (command.MarkdownContent is not null) site.MarkdownContent = command.MarkdownContent;
        if (command.IsPublished.HasValue) site.IsPublished = command.IsPublished.Value;
        site.UpdatedUtc = DateTime.UtcNow;
        site.Version++;

        await _siteRepo.UpdateAsync(site, ct);

        return new SiteDto(
            site.SiteId,
            site.BotId,
            command.BotName,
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
}
