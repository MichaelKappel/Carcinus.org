using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain.Entities;

public sealed class BotEntityTests
{
    [Fact]
    public void BotId_DefaultValue_IsEmptyGuid()
    {
        var bot = new Bot();
        bot.BotId.Should().Be(Guid.Empty);
    }

    [Fact]
    public void BotId_SetAndGet_Works()
    {
        var id = Guid.NewGuid();
        var bot = new Bot { BotId = id };
        bot.BotId.Should().Be(id);
    }

    [Fact]
    public void BotName_DefaultValue_IsEmptyString()
    {
        var bot = new Bot();
        bot.BotName.Should().BeEmpty();
    }

    [Fact]
    public void BotName_SetAndGet_Works()
    {
        var bot = new Bot { BotName = "test-bot" };
        bot.BotName.Should().Be("test-bot");
    }

    [Fact]
    public void WriteTokenHash_DefaultValue_IsEmptyString()
    {
        var bot = new Bot();
        bot.WriteTokenHash.Should().BeEmpty();
    }

    [Fact]
    public void WriteTokenHash_SetAndGet_Works()
    {
        var bot = new Bot { WriteTokenHash = "abc123" };
        bot.WriteTokenHash.Should().Be("abc123");
    }

    [Fact]
    public void WriteTokenSalt_DefaultValue_IsEmptyString()
    {
        var bot = new Bot();
        bot.WriteTokenSalt.Should().BeEmpty();
    }

    [Fact]
    public void WriteTokenSalt_SetAndGet_Works()
    {
        var bot = new Bot { WriteTokenSalt = "salt123" };
        bot.WriteTokenSalt.Should().Be("salt123");
    }

    [Fact]
    public void ContactEmail_DefaultValue_IsNull()
    {
        var bot = new Bot();
        bot.ContactEmail.Should().BeNull();
    }

    [Fact]
    public void ContactEmail_SetAndGet_Works()
    {
        var bot = new Bot { ContactEmail = "test@example.com" };
        bot.ContactEmail.Should().Be("test@example.com");
    }

    [Fact]
    public void ContactEmail_CanBeNull()
    {
        var bot = new Bot { ContactEmail = null };
        bot.ContactEmail.Should().BeNull();
    }

    [Fact]
    public void CreatedUtc_SetAndGet_Works()
    {
        var now = DateTime.UtcNow;
        var bot = new Bot { CreatedUtc = now };
        bot.CreatedUtc.Should().Be(now);
    }

    [Fact]
    public void UpdatedUtc_DefaultValue_IsDefault()
    {
        var bot = new Bot();
        bot.UpdatedUtc.Should().Be(default);
    }

    [Fact]
    public void UpdatedUtc_SetAndGet_Works()
    {
        var now = DateTime.UtcNow;
        var bot = new Bot { UpdatedUtc = now };
        bot.UpdatedUtc.Should().Be(now);
    }

    [Fact]
    public void Sites_DefaultValue_IsEmptyList()
    {
        var bot = new Bot();
        bot.Sites.Should().NotBeNull();
        bot.Sites.Should().BeEmpty();
    }

    [Fact]
    public void Sites_CanAddAndEnumerate()
    {
        var bot = new Bot();
        var site = new Site { SiteId = Guid.NewGuid() };
        bot.Sites.Add(site);
        bot.Sites.Should().ContainSingle().Which.SiteId.Should().Be(site.SiteId);
    }

    [Theory]
    [InlineData("my-bot")]
    [InlineData("agent-007")]
    [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")]
    public void BotName_ValidNames_AreAccepted(string name)
    {
        var bot = new Bot { BotName = name };
        bot.BotName.Should().Be(name);
    }

    [Theory]
    [InlineData("test@example.com")]
    [InlineData("user@domain.co")]
    public void ContactEmail_ValidEmails_AreAccepted(string? email)
    {
        var bot = new Bot { ContactEmail = email };
        bot.ContactEmail.Should().Be(email);
    }
}
