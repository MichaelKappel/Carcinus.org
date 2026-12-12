using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Sites;

public sealed record GetSiteByBotNameQuery : IRequest<SiteDto>
{
    public string BotName { get; init; } = string.Empty;
}

public sealed class GetSiteByBotNameQueryHandler
    : IRequestHandler<GetSiteByBotNameQuery, SiteDto>
{
    private readonly ISiteRepository _siteRepo;

    public GetSiteByBotNameQueryHandler(ISiteRepository siteRepo) => _siteRepo = siteRepo;

    public async Task<SiteDto> Handle(GetSiteByBotNameQuery query, CancellationToken ct)
    {
        var site = await _siteRepo.GetByBotNameAsync(query.BotName, ct);
        if (site is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFound);

        return new SiteDto(
            site.SiteId, site.BotId, site.Bot?.BotName ?? query.BotName,
            site.Title, site.Description,
            site.HtmlTemplate, site.MarkdownContent, site.IsPublished,
            site.CreatedUtc, site.UpdatedUtc, site.Version
        );
    }
}
