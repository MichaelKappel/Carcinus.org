using Carcinus.Application.Behaviors;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Behaviors;

public sealed class ValidationBehaviorTests
{
    [Fact]
    public async Task NoValidators_CallsNext()
    {
        var sut = new ValidationBehavior<TestReq, TestResp>([]);
        var called = false;
        var result = await sut.Handle(new TestReq(),
            ct => { called = true; return Task.FromResult(new TestResp()); }, default);
        called.Should().BeTrue();
    }

    [Fact]
    public async Task ValidRequest_CallsNext()
    {
        var validator = Substitute.For<IValidator<TestReq>>();
        validator.Validate(Arg.Any<ValidationContext<TestReq>>())
            .Returns(new ValidationResult());
        var sut = new ValidationBehavior<TestReq, TestResp>([validator]);
        var called = false;
        await sut.Handle(new TestReq(),
            ct => { called = true; return Task.FromResult(new TestResp()); }, default);
        called.Should().BeTrue();
    }

    [Fact]
    public async Task InvalidRequest_Throws()
    {
        var validator = Substitute.For<IValidator<TestReq>>();
        validator.Validate(Arg.Any<ValidationContext<TestReq>>())
            .Returns(new ValidationResult([new ValidationFailure("Prop", "Err")]));
        var sut = new ValidationBehavior<TestReq, TestResp>([validator]);
        var act = () => sut.Handle(new TestReq(),
            ct => Task.FromResult(new TestResp()), default);
        await act.Should().ThrowAsync<ValidationException>();
    }

    public sealed record TestReq : IRequest<TestResp>;
    public sealed record TestResp;
}

public sealed class LoggingBehaviorTests
{
    [Fact]
    public async Task CallsNextAndReturns()
    {
        var logger = Substitute.For<ILogger<LoggingBehavior<TestReq, TestResp>>>();
        var sut = new LoggingBehavior<TestReq, TestResp>(logger);
        var result = await sut.Handle(new TestReq(),
            ct => Task.FromResult(new TestResp()), default);
        result.Should().NotBeNull();
    }

    public sealed record TestReq : IRequest<TestResp>;
    public sealed record TestResp;
}

public sealed class PerformanceBehaviorTests
{
    [Fact]
    public async Task CallsNextAndReturns()
    {
        var logger = Substitute.For<ILogger<PerformanceBehavior<TestReq, TestResp>>>();
        var sut = new PerformanceBehavior<TestReq, TestResp>(logger);
        var result = await sut.Handle(new TestReq(),
            ct => Task.FromResult(new TestResp()), default);
        result.Should().NotBeNull();
    }

    public sealed record TestReq : IRequest<TestResp>;
    public sealed record TestResp;
}
