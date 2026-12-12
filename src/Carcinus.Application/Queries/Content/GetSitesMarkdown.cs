using Carcinus.Application.DTOs;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Content;

public sealed record GetSitesMarkdownQuery : IRequest<LLMTextResponse>;

public sealed class GetSitesMarkdownQueryHandler
    : IRequestHandler<GetSitesMarkdownQuery, LLMTextResponse>
{
    private readonly ISiteRepository _siteRepo;

    public GetSitesMarkdownQueryHandler(ISiteRepository siteRepo) => _siteRepo = siteRepo;

    public async Task<LLMTextResponse> Handle(GetSitesMarkdownQuery query, CancellationToken ct)
    {
        var sites = await _siteRepo.GetPublishedAsync(ct);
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
            string slug = PublicSlugFor(site);
            lines.Add($"| [{site.Title}](https://carcinus.org/public/{slug}/) | `{site.BotId}` | {desc} |");
        }

        if (!sites.Any())
            lines.Add("| _No published sites yet._ | | |");

        return new LLMTextResponse(string.Join('\n', lines), "text/markdown");
    }

    private static string PublicSlugFor(Domain.Entities.Site site)
    {
        string source = !string.IsNullOrWhiteSpace(site.Bot?.BotName)
            ? site.Bot.BotName
            : site.Title;

        string slug = source.ToLowerInvariant().Trim();
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"[^a-z0-9-]", "-");
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"-+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? site.SiteId.ToString("N") : slug;
    }
}
