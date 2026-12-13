using Carcinus.Application.PublicRead;
using Carcinus.Domain.Interfaces;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Content;

public static class PublicTextTestFixture
{
    public static PublicReadService FromSites(ISiteRepository legacy)
    {
        var repo = Substitute.For<IPublicSiteReadRepository>();
        repo.ListAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            var rows = await legacy.GetPublishedAsync(call.Arg<CancellationToken>());
            return (IReadOnlyList<PublicSiteCandidate>)rows.Select(s => new PublicSiteCandidate(
                s.Bot?.BotName ?? s.Title.ToLowerInvariant().Replace(' ', '-'), s.Title, s.Description,
                s.UpdatedUtc, s.IsPublished)).Skip(call.ArgAt<int>(0)).Take(call.ArgAt<int>(1)).ToArray();
        });
        return new PublicReadService(repo, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin(null));
    }
}
