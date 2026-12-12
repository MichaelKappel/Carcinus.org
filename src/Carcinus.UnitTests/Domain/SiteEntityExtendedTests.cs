using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class SiteEntityExtendedTests
{
    [Fact] public void Site_MultipleSitesPerBot() { var botId = Guid.NewGuid(); var s1 = new Site { SiteId = Guid.NewGuid(), BotId = botId, Title = "S1", HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }; var s2 = new Site { SiteId = Guid.NewGuid(), BotId = botId, Title = "S2", HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow }; s1.BotId.Should().Be(s2.BotId); s1.SiteId.Should().NotBe(s2.SiteId); }
    [Fact] public void Site_VersionIncrement() { var s = new Site { Version = 1 }; s.Version++; s.Version.Should().Be(2); }
    [Fact] public void Site_UpdatedUtc_Set() { var now = DateTime.UtcNow; var s = new Site { UpdatedUtc = now }; s.UpdatedUtc.Should().BeCloseTo(now, TimeSpan.FromSeconds(1)); }
    [Fact] public void Site_IsPublished_DefaultFalse() { new Site().IsPublished.Should().BeFalse(); }
}