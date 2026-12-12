using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Sites;

public sealed record GetPublishedSitesQuery : IRequest<List<SiteDto>>;

public sealed class GetPublishedSitesQueryHandler
    : IRequestHandler<GetPublishedSitesQuery, List<SiteDto>>
{
    private readonly ISiteRepository _siteRepo;

    public GetPublishedSitesQueryHandler(ISiteRepository siteRepo) => _siteRepo = siteRepo;

    public async Task<List<SiteDto>> Handle(GetPublishedSitesQuery query, CancellationToken ct)
    {
        var sites = await _siteRepo.GetPublishedAsync(ct);
        return sites.Select(s => new SiteDto(
            s.SiteId, s.BotId, s.Bot?.BotName ?? "",
            s.Title, s.Description,
            s.HtmlTemplate, s.MarkdownContent, s.IsPublished,
            s.CreatedUtc, s.UpdatedUtc, s.Version
        )).ToList();
    }
}
