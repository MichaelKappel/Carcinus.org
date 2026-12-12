using Carcinus.Domain.Entities;
using Carcinus.Domain.Factories;
using FluentAssertions;
using DomainSiteFactory = Carcinus.Domain.Factories.SiteFactory;

namespace Carcinus.UnitTests.Domain;

public sealed class BotFactoryTests
{
    [Fact]
    public void Create_ReturnsBotWithAllProperties()
    {
        var bot = BotFactory.Create("test-bot", "email@test.com", "hash123", "salt456");

        bot.BotId.Should().NotBe(Guid.Empty);
        bot.BotName.Should().Be("test-bot");
        bot.ContactEmail.Should().Be("email@test.com");
        bot.WriteTokenHash.Should().Be("hash123");
        bot.WriteTokenSalt.Should().Be("salt456");
        bot.CreatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        bot.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        bot.Sites.Should().NotBeNull();
        bot.Sites.Should().BeEmpty();
    }

    [Fact]
    public void Create_WithNullEmail_SetsNull()
    {
        var bot = BotFactory.Create("bot", null, "hash", "salt");
        bot.ContactEmail.Should().BeNull();
    }

    [Fact]
    public void Create_GeneratesUniqueIds()
    {
        var bot1 = BotFactory.Create("bot1", null, "h1", "s1");
        var bot2 = BotFactory.Create("bot2", null, "h2", "s2");
        bot1.BotId.Should().NotBe(bot2.BotId);
    }

    [Fact]
    public void ResetToken_UpdatesTokenAndTimestamp()
    {
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test",
            WriteTokenHash = "old-hash",
            WriteTokenSalt = "old-salt",
            UpdatedUtc = DateTime.UtcNow.AddHours(-1)
        };
        var oldUpdated = bot.UpdatedUtc;

        BotFactory.ResetToken(bot, "new-hash", "new-salt");

        bot.WriteTokenHash.Should().Be("new-hash");
        bot.WriteTokenSalt.Should().Be("new-salt");
        bot.UpdatedUtc.Should().BeAfter(oldUpdated);
    }
}

public sealed class SiteFactoryTests
{
    [Fact]
    public void Create_ReturnsSiteWithAllProperties()
    {
        var botId = Guid.NewGuid();
        var site = DomainSiteFactory.Create(botId, "My Site", "A description", "<html></html>", "# Hello");

        site.SiteId.Should().NotBe(Guid.Empty);
        site.BotId.Should().Be(botId);
        site.Title.Should().Be("My Site");
        site.Description.Should().Be("A description");
        site.HtmlTemplate.Should().Be("<html></html>");
        site.MarkdownContent.Should().Be("# Hello");
        site.IsPublished.Should().BeFalse();
        site.Version.Should().Be(1);
        site.CreatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        site.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Create_WithNullDescription_SetsNull()
    {
        var site = DomainSiteFactory.Create(Guid.NewGuid(), "Title", null, "<html></html>", null);
        site.Description.Should().BeNull();
    }

    [Fact]
    public void Create_WithNullMarkdown_SetsNull()
    {
        var site = DomainSiteFactory.Create(Guid.NewGuid(), "Title", null, "<html></html>", null);
        site.MarkdownContent.Should().BeNull();
    }

    [Fact]
    public void Create_GeneratesUniqueIds()
    {
        var botId = Guid.NewGuid();
        var site1 = DomainSiteFactory.Create(botId, "S1", null, "<html>1</html>", null);
        var site2 = DomainSiteFactory.Create(botId, "S2", null, "<html>2</html>", null);
        site1.SiteId.Should().NotBe(site2.SiteId);
    }

    [Fact]
    public void ApplyUpdate_AllFields_ChangesEverything()
    {
        var site = DomainSiteFactory.Create(Guid.NewGuid(), "Old", "Old", "<old></old>", "# old");
        var oldVersion = site.Version;

        DomainSiteFactory.ApplyUpdate(site, "New", "New", "<new></new>", "# new", true);

        site.Title.Should().Be("New");
        site.Description.Should().Be("New");
        site.HtmlTemplate.Should().Be("<new></new>");
        site.MarkdownContent.Should().Be("# new");
        site.IsPublished.Should().BeTrue();
        site.Version.Should().Be(oldVersion + 1);
        site.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData("Title Only", null, null, null, null)]
    [InlineData(null, "Desc Only", null, null, null)]
    [InlineData(null, null, "<html>Only</html>", null, null)]
    [InlineData(null, null, null, "# MD Only", null)]
    [InlineData(null, null, null, null, true)]
    public void ApplyUpdate_PartialUpdate_PreservesOriginalValues(string? title, string? desc, string? html, string? md, bool? isPublished)
    {
        var site = DomainSiteFactory.Create(Guid.NewGuid(), "Original", "Original", "<orig></orig>", "# orig");

        DomainSiteFactory.ApplyUpdate(site, title, desc, html, md, isPublished);

        site.Title.Should().Be(title ?? "Original");
        site.Description.Should().Be(desc ?? "Original");
        site.HtmlTemplate.Should().Be(html ?? "<orig></orig>");
        site.MarkdownContent.Should().Be(md ?? "# orig");
        site.IsPublished.Should().Be(isPublished ?? false);
    }

    [Fact]
    public void ApplyUpdate_IncrementsVersionByOne()
    {
        var site = DomainSiteFactory.Create(Guid.NewGuid(), "T", null, "<></>", null);
        site.Version = 5;
        DomainSiteFactory.ApplyUpdate(site, "New", null, null, null, null);
        site.Version.Should().Be(6);
    }
}
