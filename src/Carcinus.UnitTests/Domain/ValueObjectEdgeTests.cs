using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class BotNameEdgeTests
{
    [Theory]
    [InlineData("api")]
    [InlineData("admin")]
    [InlineData("www")]
    [InlineData("public")]
    [InlineData("sites")]
    [InlineData("status")]
    [InlineData("login")]
    [InlineData("health")]
    public void Create_ReservedName_Throws(string name)
    {
        var act = () => BotName.Create(name);
        act.Should().Throw<ArgumentException>();
    }
}

public sealed class EmailEdgeTests
{
    [Theory]
    [InlineData("a@b")]
    [InlineData("user@domain.com")]
    [InlineData("test@sub.domain.co.uk")]
    [InlineData("user+tag@example.com")]
    public void Create_ValidEmails_ReturnEmail(string input)
    {
        var email = Email.Create(input);
        email.Should().NotBeNull();
        email!.Value.Should().Be(input.ToLowerInvariant());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("notanemail")]
    [InlineData("missingat")]
    public void Create_InvalidEmails_ReturnNull(string input)
    {
        Email.Create(input).Should().BeNull();
    }

    [Fact]
    public void Create_WithLeadingTrailingSpaces_Trims()
    {
        var email = Email.Create("  user@domain.com  ");
        email!.Value.Should().Be("user@domain.com");
    }

    [Fact]
    public void ToString_ReturnsValue()
    {
        var email = Email.Create("test@test.com");
        email!.ToString().Should().Be("test@test.com");
    }

    [Fact]
    public void ImplicitConversion_NullEmail_ReturnsNullString()
    {
        Email? e = null;
        string? s = e;
        s.Should().BeNull();
    }
}