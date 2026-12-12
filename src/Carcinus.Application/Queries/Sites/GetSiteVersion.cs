using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Sites;

public sealed record GetSiteVersionQuery : IRequest<SiteDto>
{
    public Guid SiteId { get; init; }
    public DateTime Timestamp { get; init; }
}

public sealed class GetSiteVersionQueryHandler
    : IRequestHandler<GetSiteVersionQuery, SiteDto>
{
    private readonly ISiteRepository _siteRepo;

    public GetSiteVersionQueryHandler(ISiteRepository siteRepo) => _siteRepo = siteRepo;

    public async Task<SiteDto> Handle(GetSiteVersionQuery query, CancellationToken ct)
    {
        var site = await _siteRepo.GetVersionAtTimestampAsync(query.SiteId, query.Timestamp, ct);
        if (site is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFoundRollback);

        return new SiteDto(
            site.SiteId, site.BotId, site.Bot?.BotName ?? "",
            site.Title, site.Description,
            site.HtmlTemplate, site.MarkdownContent, site.IsPublished,
            site.CreatedUtc, site.UpdatedUtc, site.Version
        );
    }
}
