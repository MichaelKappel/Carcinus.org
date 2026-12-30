using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Application.Queries.Sites;

public sealed class OwnedSiteReader(ISiteRepository sites, IBotRepository bots, ITokenService tokens)
{
    private Task<Bot> OwnerAsync(string? name, string? token, CancellationToken ct) =>
        BotOwnerAccess.RequireAsync(bots, tokens, name, token, ct);

    public async Task<SiteDto> ByIdAsync(Guid id, string? name, string? token, CancellationToken ct)
    {
        Bot owner = await OwnerAsync(name, token, ct);
        return Project(await sites.GetByIdAsync(id, ct), owner);
    }

    public async Task<SiteDto> ByNameAsync(string name, string? token, CancellationToken ct)
    {
        Bot owner = await OwnerAsync(name, token, ct);
        List<Site> rows = await sites.GetOwnedAsync(owner.BotId, ct);
        if (rows.Count != 1) throw new NotFoundException(ErrorCodes.SiteNotFound);
        return Project(rows[0], owner);
    }

    public async Task<IReadOnlyList<SiteDto>> ListAsync(string? name, string? token, CancellationToken ct)
    {
        Bot owner = await OwnerAsync(name, token, ct);
        return (await sites.GetOwnedAsync(owner.BotId, ct)).Select(s => Project(s, owner)).ToArray();
    }

    public async Task<SiteDto> VersionAsync(Guid id, DateTime timestamp, string? name, string? token, CancellationToken ct)
    {
        Bot owner = await OwnerAsync(name, token, ct);
        _ = Project(await sites.GetByIdAsync(id, ct), owner);
        return Project(await sites.GetVersionAtTimestampAsync(id, timestamp, ct), owner);
    }

    private static SiteDto Project(Site? site, Bot owner)
    {
        if (site is null || site.BotId != owner.BotId) throw new NotFoundException(ErrorCodes.SiteNotFound);
        return new(site.SiteId, site.BotId, owner.BotName, site.Title, site.Description, site.HtmlTemplate,
            site.MarkdownContent, site.IsPublished, site.CreatedUtc, site.UpdatedUtc, site.Version);
    }
}
