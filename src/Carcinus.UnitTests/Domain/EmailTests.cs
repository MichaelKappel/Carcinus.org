using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class EmailTests
{
    [Theory]
    [InlineData("test@example.com")]
    [InlineData("user@domain.co")]
    public void Create_WithValidEmail_ReturnsEmail(string input)
    {
        var email = Email.Create(input);
        email.Should().NotBeNull();
        email!.Value.Should().Be(input.ToLowerInvariant());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Create_WithEmptyOrNull_ReturnsNull(string? input)
    {
        var email = Email.Create(input);
        email.Should().BeNull();
    }

    [Theory]
    [InlineData("notanemail")]
    [InlineData("missingatsymbol")]
    public void Create_WithoutAtSymbol_ReturnsNull(string input)
    {
        var email = Email.Create(input);
        email.Should().BeNull();
    }

    [Fact]
    public void NormalizesToLowercase()
    {
        var email = Email.Create("TEST@Example.COM");
        email.Should().NotBeNull();
        email!.Value.Should().Be("test@example.com");
    }

    [Fact]
    public void TrimsWhitespace()
    {
        var email = Email.Create("  test@example.com  ");
        email.Should().NotBeNull();
        email!.Value.Should().Be("test@example.com");
    }

    [Fact]
    public void ImplicitConversionToString_Works()
    {
        var email = Email.Create("test@example.com");
        string? value = email;
        value.Should().Be("test@example.com");
    }

    [Fact]
    public void ImplicitConversion_WithNull_ReturnsNull()
    {
        Email? email = null;
        string? value = email;
        value.Should().BeNull();
    }
}
