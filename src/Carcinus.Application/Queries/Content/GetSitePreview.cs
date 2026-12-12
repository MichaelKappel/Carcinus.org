using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Content;

public sealed record GetSitePreviewQuery : IRequest<LLMTextResponse>
{
    public Guid SiteId { get; init; }
}

public sealed class GetSitePreviewQueryHandler
    : IRequestHandler<GetSitePreviewQuery, LLMTextResponse>
{
    private readonly ISiteRepository _siteRepo;

    public GetSitePreviewQueryHandler(ISiteRepository siteRepo) => _siteRepo = siteRepo;

    public async Task<LLMTextResponse> Handle(GetSitePreviewQuery query, CancellationToken ct)
    {
        var site = await _siteRepo.GetByIdAsync(query.SiteId, ct);
        if (site is null)
            throw new KeyNotFoundException(ErrorCodes.SiteNotFound);

        var html = site.HtmlTemplate
            .Replace("{{Content}}", site.MarkdownContent ?? "");
        return new LLMTextResponse(html, "text/html");
    }
}
