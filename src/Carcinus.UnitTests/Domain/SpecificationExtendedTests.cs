using Carcinus.Domain.Factories;
using Carcinus.Domain.Specifications;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class SpecificationExtendedTests
{
    [Fact]
    public void OrSpecification_BothTrue_ReturnsTrue()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive")
            .Or(new DelegateSpecification<int>(x => x > 5, ">5"));
        spec.IsSatisfiedBy(10).Should().BeTrue();
    }

    [Fact]
    public void OrSpecification_ErrorMessage_CombinesBoth()
    {
        var spec = new DelegateSpecification<int>(x => x > 10, ">10")
            .Or(new DelegateSpecification<int>(x => x < 0, "<0"));
        spec.ErrorMessage.Should().Contain(">10");
        spec.ErrorMessage.Should().Contain("<0");
    }

    [Fact]
    public void NotSpecification_ErrorMessage_Prefixed()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive").Not();
        spec.ErrorMessage.Should().Contain("Not");
    }

    [Fact]
    public void AndSpecification_ErrorMessage_IncludesBoth()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive")
            .And(new DelegateSpecification<int>(x => x < 10, "less than 10"));
        spec.ErrorMessage.Should().Contain("positive");
        spec.ErrorMessage.Should().Contain("less than 10");
    }

    [Fact]
    public void DelegateSpecification_ErrorMessage_Stored()
    {
        var spec = new DelegateSpecification<string>(x => x.Length > 3, "Must be longer than 3");
        spec.ErrorMessage.Should().Be("Must be longer than 3");
    }

    [Fact]
    public void Composite_AndOrNot_Works()
    {
        var spec = new DelegateSpecification<int>(x => x > 0, "positive")
            .And(new DelegateSpecification<int>(x => x < 100, "less than 100"))
            .Or(new DelegateSpecification<int>(x => x == -1, "is -1"));
        spec.IsSatisfiedBy(50).Should().BeTrue();
        spec.IsSatisfiedBy(-1).Should().BeTrue();
        spec.IsSatisfiedBy(150).Should().BeFalse();
    }
}
