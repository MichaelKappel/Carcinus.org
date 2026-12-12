using Carcinus.Domain.Factories;
using FluentAssertions;
using Carcinus.Domain.Specifications;

namespace Carcinus.UnitTests.Domain;

public sealed class SpecificationTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void IsNotEmpty_WhenEmpty_ReturnsFalse(string? input)
    {
        BotSpecifications.IsNotEmpty.IsSatisfiedBy(input!).Should().BeFalse();
    }

    [Fact]
    public void IsNotEmpty_WhenValid_ReturnsTrue()
    {
        BotSpecifications.IsNotEmpty.IsSatisfiedBy("my-bot").Should().BeTrue();
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("a")]
    public void HasValidLength_WhenTooShort_ReturnsFalse(string input)
    {
        BotSpecifications.HasValidLength.IsSatisfiedBy(input).Should().BeFalse();
    }

    [Fact]
    public void HasValidLength_WhenTooLong_ReturnsFalse()
    {
        BotSpecifications.HasValidLength.IsSatisfiedBy(new string('x', 61)).Should().BeFalse();
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("valid-name")]
    [InlineData("test123")]
    public void HasValidLength_WhenValid_ReturnsTrue(string input)
    {
        BotSpecifications.HasValidLength.IsSatisfiedBy(input).Should().BeTrue();
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("has_underscore")]
    [InlineData("CAPITALS")]
    [InlineData("dots.here")]
    public void HasValidPattern_WhenInvalid_ReturnsFalse(string input)
    {
        BotSpecifications.HasValidPattern.IsSatisfiedBy(input).Should().BeFalse();
    }

    [Theory]
    [InlineData("my-bot")]
    [InlineData("abc123")]
    [InlineData("test-v2-final")]
    public void HasValidPattern_WhenValid_ReturnsTrue(string input)
    {
        BotSpecifications.HasValidPattern.IsSatisfiedBy(input).Should().BeTrue();
    }

    [Theory]
    [InlineData("api")]
    [InlineData("admin")]
    [InlineData("www")]
    [InlineData("swagger")]
    public void IsNotReserved_WhenReserved_ReturnsFalse(string input)
    {
        BotSpecifications.IsNotReserved.IsSatisfiedBy(input).Should().BeFalse();
    }

    [Fact]
    public void IsNotReserved_WhenNotReserved_ReturnsTrue()
    {
        BotSpecifications.IsNotReserved.IsSatisfiedBy("my-unique-bot").Should().BeTrue();
    }

    [Fact]
    public void ValidBotName_WhenCompletelyValid_ReturnsTrue()
    {
        BotSpecifications.ValidBotName.IsSatisfiedBy("valid-bot").Should().BeTrue();
    }

    [Fact]
    public void ValidBotName_WhenInvalid_ReturnsFalse()
    {
        BotSpecifications.ValidBotName.IsSatisfiedBy("admin").Should().BeFalse();
    }

    [Fact]
    public void AndSpecification_BothTrue_ReturnsTrue()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive")
            .And(new DelegateSpecification<int>(x => x < 10, "less than 10"));
        spec.IsSatisfiedBy(5).Should().BeTrue();
    }

    [Fact]
    public void AndSpecification_OneFalse_ReturnsFalse()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive")
            .And(new DelegateSpecification<int>(x => x < 10, "less than 10"));
        spec.IsSatisfiedBy(15).Should().BeFalse();
        spec.ErrorMessage.Should().Contain("positive");
        spec.ErrorMessage.Should().Contain("less than 10");
    }

    [Fact]
    public void OrSpecification_BothFalse_ReturnsFalse()
    {
        var spec = new DelegateSpecification<int>(x => x > 10, ">10")
            .Or(new DelegateSpecification<int>(x => x < 0, "<0"));
        spec.IsSatisfiedBy(5).Should().BeFalse();
    }

    [Fact]
    public void OrSpecification_OneTrue_ReturnsTrue()
    {
        var spec = new DelegateSpecification<int>(x => x > 10, ">10")
            .Or(new DelegateSpecification<int>(x => x < 0, "<0"));
        spec.IsSatisfiedBy(15).Should().BeTrue();
    }

    [Fact]
    public void NotSpecification_TrueBecomesFalse()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive").Not();
        spec.IsSatisfiedBy(5).Should().BeFalse();
    }

    [Fact]
    public void NotSpecification_FalseBecomesTrue()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive").Not();
        spec.IsSatisfiedBy(-5).Should().BeTrue();
    }
}
