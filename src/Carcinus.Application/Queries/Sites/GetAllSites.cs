using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Sites;

public sealed record GetAllSitesQuery : IRequest<List<SiteDto>>;

public sealed class GetAllSitesQueryHandler
    : IRequestHandler<GetAllSitesQuery, List<SiteDto>>
{
    private readonly ISiteRepository _siteRepo;

    public GetAllSitesQueryHandler(ISiteRepository siteRepo) => _siteRepo = siteRepo;

    public async Task<List<SiteDto>> Handle(GetAllSitesQuery query, CancellationToken ct)
    {
        var sites = await _siteRepo.GetAllAsync(ct);
        return sites.Select(s => new SiteDto(
            s.SiteId, s.BotId, s.Bot?.BotName ?? "",
            s.Title, s.Description,
            s.HtmlTemplate, s.MarkdownContent, s.IsPublished,
            s.CreatedUtc, s.UpdatedUtc, s.Version
        )).ToList();
    }
}
