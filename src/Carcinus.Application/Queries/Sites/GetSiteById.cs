using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Sites;

public sealed record GetSiteByIdQuery : IRequest<SiteDto>
{
    public Guid SiteId { get; init; }
}

public sealed class GetSiteByIdQueryHandler
    : IRequestHandler<GetSiteByIdQuery, SiteDto>
{
    private readonly ISiteRepository _siteRepo;

    public GetSiteByIdQueryHandler(ISiteRepository siteRepo) => _siteRepo = siteRepo;

    public async Task<SiteDto> Handle(GetSiteByIdQuery query, CancellationToken ct)
    {
        var site = await _siteRepo.GetByIdAsync(query.SiteId, ct);
        if (site is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFound);

        return MapToDto(site);
    }

    private static SiteDto MapToDto(Site site) => new(
        site.SiteId, site.BotId, site.Bot?.BotName ?? "",
        site.Title, site.Description,
        site.HtmlTemplate, site.MarkdownContent, site.IsPublished,
        site.CreatedUtc, site.UpdatedUtc, site.Version
    );
}
