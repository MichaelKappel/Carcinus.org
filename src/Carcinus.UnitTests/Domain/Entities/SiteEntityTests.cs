using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Entities;

public sealed class SiteEntityTests
{
    [Fact]
    public void SiteId_DefaultValue_IsEmptyGuid()
    {
        var site = new Site();
        site.SiteId.Should().Be(Guid.Empty);
    }

    [Fact]
    public void SiteId_SetAndGet_Works()
    {
        var id = Guid.NewGuid();
        var site = new Site { SiteId = id };
        site.SiteId.Should().Be(id);
    }

    [Fact]
    public void BotId_DefaultValue_IsEmptyGuid()
    {
        var site = new Site();
        site.BotId.Should().Be(Guid.Empty);
    }

    [Fact]
    public void BotId_SetAndGet_Works()
    {
        var id = Guid.NewGuid();
        var site = new Site { BotId = id };
        site.BotId.Should().Be(id);
    }

    [Fact]
    public void Bot_NavigationProperty_CanBeSet()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "test" };
        var site = new Site { BotId = bot.BotId, Bot = bot };
        site.Bot.Should().Be(bot);
        site.Bot.BotName.Should().Be("test");
    }

    [Fact]
    public void Bot_NavigationProperty_DefaultIsNull()
    {
        var site = new Site();
        site.Bot.Should().BeNull();
    }

    [Fact]
    public void Title_DefaultValue_IsEmptyString()
    {
        var site = new Site();
        site.Title.Should().BeEmpty();
    }

    [Fact]
    public void Title_SetAndGet_Works()
    {
        var site = new Site { Title = "My Site" };
        site.Title.Should().Be("My Site");
    }

    [Fact]
    public void Description_DefaultValue_IsNull()
    {
        var site = new Site();
        site.Description.Should().BeNull();
    }

    [Fact]
    public void Description_SetAndGet_Works()
    {
        var site = new Site { Description = "A great site" };
        site.Description.Should().Be("A great site");
    }

    [Fact]
    public void HtmlTemplate_DefaultValue_IsEmptyString()
    {
        var site = new Site();
        site.HtmlTemplate.Should().BeEmpty();
    }

    [Fact]
    public void HtmlTemplate_SetAndGet_Works()
    {
        var site = new Site { HtmlTemplate = "<html>Hello</html>" };
        site.HtmlTemplate.Should().Be("<html>Hello</html>");
    }

    [Fact]
    public void MarkdownContent_DefaultValue_IsNull()
    {
        var site = new Site();
        site.MarkdownContent.Should().BeNull();
    }

    [Fact]
    public void MarkdownContent_SetAndGet_Works()
    {
        var site = new Site { MarkdownContent = "# Header" };
        site.MarkdownContent.Should().Be("# Header");
    }

    [Fact]
    public void IsPublished_DefaultValue_IsFalse()
    {
        var site = new Site();
        site.IsPublished.Should().BeFalse();
    }

    [Fact]
    public void IsPublished_SetAndGet_Works()
    {
        var site = new Site { IsPublished = true };
        site.IsPublished.Should().BeTrue();
    }

    [Fact]
    public void CreatedUtc_SetAndGet_Works()
    {
        var now = DateTime.UtcNow;
        var site = new Site { CreatedUtc = now };
        site.CreatedUtc.Should().Be(now);
    }

    [Fact]
    public void UpdatedUtc_SetAndGet_Works()
    {
        var now = DateTime.UtcNow;
        var site = new Site { UpdatedUtc = now };
        site.UpdatedUtc.Should().Be(now);
    }

    [Fact]
    public void Version_DefaultValue_IsOne()
    {
        var site = new Site();
        site.Version.Should().Be(1);
    }

    [Fact]
    public void Version_SetAndGet_Works()
    {
        var site = new Site { Version = 5 };
        site.Version.Should().Be(5);
    }

    [Fact]
    public void Version_IncrementsCorrectly()
    {
        var site = new Site { Version = 1 };
        site.Version++;
        site.Version.Should().Be(2);
    }
}
