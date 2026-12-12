using Carcinus.Domain.ValueObjects;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class BotNameTests
{
    [Theory]
    [InlineData("my-bot")]
    [InlineData("test123")]
    [InlineData("a-b-c")]
    [InlineData("agent")]
    public void Create_WithValidName_ReturnsBotName(string input)
    {
        var result = BotName.Create(input);
        result.Value.Should().Be(input);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Create_WithEmptyName_Throws(string? input)
    {
        var act = () => BotName.Create(input!);
        act.Should().Throw<ArgumentException>().WithMessage("BotName is required.");
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("a")]
    public void Create_WithTooShortName_Throws(string input)
    {
        var act = () => BotName.Create(input);
        act.Should().Throw<ArgumentException>().WithMessage("BotName length must be between 3 and 60 characters.");
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("has_underscore")]
    public void Create_WithInvalidPattern_Throws(string input)
    {
        var act = () => BotName.Create(input);
        act.Should().Throw<ArgumentException>().WithMessage("BotName must use lowercase letters/numbers and optional single dashes.");
    }

    [Theory]
    [InlineData("api")]
    [InlineData("admin")]
    [InlineData("www")]
    public void Create_WithReservedName_Throws(string input)
    {
        var act = () => BotName.Create(input);
        act.Should().Throw<ArgumentException>().WithMessage("BotName is reserved.");
    }

    [Fact]
    public void Create_WithInvalidFileNameChars_Throws()
    {
        var act = () => BotName.Create("invalid|name");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ImplicitConversionToString_Works()
    {
        var name = BotName.Create("my-bot");
        string value = name;
        value.Should().Be("my-bot");
    }

    [Fact]
    public void NormalizesToLowercase()
    {
        var name = BotName.Create("MY-BOT");
        name.Value.Should().Be("my-bot");
    }

    [Fact]
    public void TrimsWhitespace()
    {
        var name = BotName.Create("  my-bot  ");
        name.Value.Should().Be("my-bot");
    }

    [Fact]
    public void ToString_ReturnsValue()
    {
        var name = BotName.Create("my-bot");
        name.ToString().Should().Be("my-bot");
    }
}
