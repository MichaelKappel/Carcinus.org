using Carcinus.Application.DTOs;
using Carcinus.Application.PublicRead;
using MediatR;

namespace Carcinus.Application.Queries.Content;

public sealed record GetSitesMarkdownQuery : IRequest<LLMTextResponse>;

public sealed class GetSitesMarkdownQueryHandler
    : IRequestHandler<GetSitesMarkdownQuery, LLMTextResponse>
{
    private readonly PublicReadService _publicRead;

    public GetSitesMarkdownQueryHandler(PublicReadService publicRead) => _publicRead = publicRead;

    public async Task<LLMTextResponse> Handle(GetSitesMarkdownQuery query, CancellationToken ct)
    {
        var page = await _publicRead.ListSitesAsync(0, PublicReadCatalog.MaxPageSize, ct);
        var sites = page.Data?.Items ?? [];
        var lines = new List<string>
        {
            "# Published Sites",
            "",
            "| Site | Bot | Description |",
            "|------|-----|-------------|"
        };

        foreach (var site in sites)
        {
            var desc = site.Description ?? "";
            string slug = site.Slug;
            lines.Add($"| [{PublicText.Escape(site.Title)}]({site.PublicUrl}) | `{slug}` | {PublicText.Escape(desc)} |");
        }

        if (page.Data is not null && !sites.Any())
            lines.Add("| _No published sites yet._ | | |");

        if (page.Data is null) lines.Add("Public directory temporarily unavailable. Use GET /api/v2/public/sites to retry; this is not an empty result.");
        else if (page.Data.NextOffset is int next) lines.Add($"More published sites: /api/v2/public/sites?offset={next}&limit={PublicReadCatalog.MaxPageSize}");
        return new LLMTextResponse(string.Join('\n', lines), "text/markdown");
    }
}
