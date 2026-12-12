using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class BotNameExtendedTests
{
    [Fact]
    public void Create_WithSixtyCharName_Succeeds()
    {
        var name = new string('x', 60);
        var result = BotName.Create(name);
        result.Value.Should().HaveLength(60);
    }

    [Fact]
    public void Create_WithSixtyOneCharName_Throws()
    {
        var name = new string('x', 61);
        var act = () => BotName.Create(name);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithDotDot_Throws()
    {
        var act = () => BotName.Create("test..name");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithForwardSlash_Throws()
    {
        var act = () => BotName.Create("test/name");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithBackslash_Throws()
    {
        var act = () => BotName.Create("test\\name");
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("my-bot")]
    [InlineData("test123")]
    [InlineData("a-b-c")]
    public void Equality_SameValue_AreEqual(string name)
    {
        var a = BotName.Create(name);
        var b = BotName.Create(name);
        a.Should().Be(b);
    }

    [Fact]
    public void Equality_DifferentValue_AreNotEqual()
    {
        var a = BotName.Create("bot-a");
        var b = BotName.Create("bot-b");
        a.Should().NotBe(b);
    }

    [Theory]
    [InlineData("  leading")]
    [InlineData("trailing  ")]
    [InlineData("  both  ")]
    public void Create_TrimsWhitespace(string input)
    {
        var result = BotName.Create(input);
        result.Value.Should().Be(input.Trim());
    }

    [Fact]
    public void Create_CaseInsensitive_Normalizes()
    {
        var result = BotName.Create("MY-BOT");
        result.Value.Should().Be("my-bot");
    }
}

public sealed class EmailExtendedTests
{
    [Fact]
    public void Create_WithValidEmail_ReturnsEmail()
    {
        var email = Email.Create("user@domain.com");
        email.Should().NotBeNull();
        email!.Value.Should().Be("user@domain.com");
    }

    [Fact]
    public void Create_WithUppercaseDomain_Normalizes()
    {
        var email = Email.Create("User@Domain.COM");
        email!.Value.Should().Be("user@domain.com");
    }

    [Fact]
    public void Create_WithWhitespace_Trims()
    {
        var email = Email.Create("  user@domain.com  ");
        email!.Value.Should().Be("user@domain.com");
    }

    [Fact]
    public void Create_WithEmptyString_ReturnsNull()
    {
        Email.Create("").Should().BeNull();
    }

    [Fact]
    public void ToString_ReturnsValue()
    {
        var email = Email.Create("user@domain.com");
        email!.ToString().Should().Be("user@domain.com");
    }

    [Fact]
    public void ImplicitConversion_NullEmail_ReturnsNullString()
    {
        Email? email = null;
        string? result = email;
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("a@b.c")]
    [InlineData("test@example.com")]
    [InlineData("user+tag@domain.co.uk")]
    public void Create_VariousValidEmails_AllWork(string input)
    {
        var email = Email.Create(input);
        email.Should().NotBeNull();
        email!.Value.Should().Be(input.ToLowerInvariant());
    }
}
