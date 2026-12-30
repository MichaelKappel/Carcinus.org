using Carcinus.Web;
using Xunit;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class PublicReleaseHistoryTests
{
    [Fact]
    public void EmbeddedHistoryMatchesRunningAssembly()
    {
        Assert.True(PublicReleaseHistory.MatchesRunningVersion);
        Assert.Equal(SiteRelease.Version, PublicReleaseHistory.Entries[0].Version);
    }

    [Fact]
    public void NumberedHistoryIsUniqueDescendingAndNonempty()
    {
        IReadOnlyList<PublicReleaseEntry> entries = PublicReleaseHistory.Entries;
        Assert.NotEmpty(entries);
        Assert.Equal(entries.Count, entries.Select(e => e.Version).Distinct().Count());
        foreach (PublicReleaseEntry entry in entries)
        {
            Assert.Matches(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$", entry.Version);
            Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            Assert.False(string.IsNullOrWhiteSpace(entry.Summary));
        }
        Assert.Equal(entries.Select(e => Version.Parse(e.Version)).OrderByDescending(v => v),
            entries.Select(e => Version.Parse(e.Version)));
    }
}
