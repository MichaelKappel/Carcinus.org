using System.Data.Common;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Carcinus.Infrastructure.PublicRead;

internal sealed class EfPublicSiteReadRepository(SiteFactoryDbContext db, ILogger<EfPublicSiteReadRepository> logger) : IPublicSiteReadRepository
{
    // One predicate for metadata and HTML; ambiguous current rows fail closed.
    private IQueryable<Site> Published => db.Sites.AsNoTracking().Where(s => s.IsPublished && s.Bot != null &&
        !db.Sites.Any(other => other.BotId == s.BotId && other.SiteId != s.SiteId));

    public Task<IReadOnlyList<PublicSiteCandidate>> ListAsync(int offset, int count, CancellationToken ct) =>
        ReadAsync(Published.OrderBy(s => s.Bot!.BotName).ThenBy(s => s.SiteId).Skip(offset).Take(count), ct);

    public Task<IReadOnlyList<PublicSiteCandidate>> FindAsync(string slug, CancellationToken ct) =>
        ReadAsync(Published.Where(s => s.Bot!.BotName == slug).Take(2), ct);

    public Task<IReadOnlyList<PublicSiteCandidate>> SearchAsync(string term, int count, CancellationToken ct) =>
        ReadAsync(Published.Where(s => s.Bot!.BotName.Contains(term) || s.Title.Contains(term) || (s.Description != null && s.Description.Contains(term)))
            .OrderByDescending(s => s.UpdatedUtc).ThenBy(s => s.SiteId).Take(count), ct);

    public Task<IReadOnlyList<PublicSiteCandidate>> NewestAsync(DateTime since, int count, CancellationToken ct) =>
        ReadAsync(Published.Where(s => s.Bot!.CreatedUtc >= since).OrderByDescending(s => s.Bot!.CreatedUtc).ThenBy(s => s.SiteId).Take(count), ct);

    public Task<IReadOnlyList<PublicSiteCandidate>> ChangedAsync(DateTime since, int count, CancellationToken ct) =>
        ReadAsync(Published.Where(s => s.UpdatedUtc >= since).OrderBy(s => s.UpdatedUtc).ThenBy(s => s.SiteId).Take(count), ct);

    public async Task<IReadOnlyList<PublicSiteContentCandidate>> FindContentAsync(string slug, CancellationToken ct)
    {
        try
        {
            return await Published.Where(s => s.Bot!.BotName == slug).Take(2)
                .Select(s => new PublicSiteContentCandidate(new PublicSiteCandidate(s.Bot!.BotName, s.Title, s.Description, s.UpdatedUtc, s.IsPublished), s.HtmlTemplate, s.MarkdownContent)).ToListAsync(ct);
        }
        catch (Exception ex) when (ex is DbException or TimeoutException || ex is InvalidOperationException { InnerException: DbException })
        {
            ct.ThrowIfCancellationRequested();
            logger.LogWarning("Public content SQL read failed ({ErrorType}).", ex.GetType().Name);
            throw new PublicReadUnavailableException();
        }
    }

    private async Task<IReadOnlyList<PublicSiteCandidate>> ReadAsync(IQueryable<Site> query, CancellationToken ct)
    {
        try
        {
            return await query.Select(s => new PublicSiteCandidate(s.Bot!.BotName, s.Title, s.Description, s.UpdatedUtc, s.IsPublished)).ToListAsync(ct);
        }
        catch (Exception ex) when (ex is DbException or TimeoutException || ex is InvalidOperationException { InnerException: DbException })
        {
            ct.ThrowIfCancellationRequested();
            // Never expose connection strings, exception text or SQL details to clients.
            logger.LogWarning("Public metadata SQL read failed ({ErrorType}).", ex.GetType().Name);
            throw new PublicReadUnavailableException();
        }
    }
}
