using Carcinus.Application.Behaviors;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Application;

public sealed record SaveCommand : IRequest<string>;
public sealed record ReadQuery : IRequest<string>;
public sealed record AIntCmd : IRequest<int>;

public sealed class AuditBehaviorBehavioralTests
{
    [Fact]
    public async Task LogsAuditEntry_OnCommand()
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        var behavior = new AuditBehavior<SaveCommand, string>(auditLogger);
        RequestHandlerDelegate<string> next = ct => Task.FromResult("ok");

        var result = await behavior.Handle(new SaveCommand(), next, CancellationToken.None);

        result.Should().Be("ok");
        await auditLogger.Received(1).LogAsync(
            Arg.Is<AuditEntry>(e => e.EntityType == "SaveCommand" &&
                                     e.ActorType == "Pipeline" &&
                                     e.ActorId == "system"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReadsAreNotAudited()
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        var behavior = new AuditBehavior<ReadQuery, string>(auditLogger);
        RequestHandlerDelegate<string> next = ct => Task.FromResult("data");

        var result = await behavior.Handle(new ReadQuery(), next, CancellationToken.None);

        result.Should().Be("data");
        await auditLogger.DidNotReceiveWithAnyArgs().LogAsync(default!, default);
    }

    [Fact]
    public async Task AFailingAuditLogKeepsTheAnswer()
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        auditLogger.LogAsync(default!, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("log is down")));
        RequestHandlerDelegate<string> next = ct => Task.FromResult("saved");
        (await new AuditBehavior<SaveCommand, string>(auditLogger).Handle(new SaveCommand(), next, CancellationToken.None)).Should().Be("saved");
    }

    [Fact]
    public async Task StripsSuffixFromAction()
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        var behavior = new AuditBehavior<SaveCommand, string>(auditLogger);
        RequestHandlerDelegate<string> next = ct => Task.FromResult("x");

        await behavior.Handle(new SaveCommand(), next, CancellationToken.None);

        await auditLogger.Received(1).LogAsync(
            Arg.Is<AuditEntry>(e => e.Action == "Save"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReturnsHandlerResponse()
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        var behavior = new AuditBehavior<AIntCmd, int>(auditLogger);
        RequestHandlerDelegate<int> next = ct => Task.FromResult(42);

        var result = await behavior.Handle(new AIntCmd(), next, CancellationToken.None);

        result.Should().Be(42);
    }
}

public sealed record PReq : IRequest<string>;
public sealed record PIntReq : IRequest<int>;

public sealed class PerformanceBehaviorBehavioralTests
{
    [Fact]
    public async Task FastHandler_NoWarningLogged()
    {
        var logger = Substitute.For<ILogger<PerformanceBehavior<PReq, string>>>();
        var behavior = new PerformanceBehavior<PReq, string>(logger);
        RequestHandlerDelegate<string> next = ct => Task.FromResult("fast");

        var result = await behavior.Handle(new PReq(), next, CancellationToken.None);

        result.Should().Be("fast");
        logger.DidNotReceive().Log(
            LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<object>(), Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task SlowHandler_LogsWarning()
    {
        var logger = Substitute.For<ILogger<PerformanceBehavior<PReq, string>>>();
        var behavior = new PerformanceBehavior<PReq, string>(logger);
        RequestHandlerDelegate<string> next = async ct =>
        {
            await Task.Delay(600, ct);
            return "slow";
        };

        var result = await behavior.Handle(new PReq(), next, CancellationToken.None);

        result.Should().Be("slow");
        logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o!.ToString()!.Contains("PReq")),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ReturnsResponse_RegardlessOfSpeed()
    {
        var logger = Substitute.For<ILogger<PerformanceBehavior<PIntReq, int>>>();
        var behavior = new PerformanceBehavior<PIntReq, int>(logger);
        RequestHandlerDelegate<int> next = ct => Task.FromResult(99);

        var result = await behavior.Handle(new PIntReq(), next, CancellationToken.None);

        result.Should().Be(99);
    }
}

public sealed record LCmd : IRequest<string>;
public sealed record LQry : IRequest<string>;
public sealed record LIntCmd : IRequest<int>;

public sealed class LoggingBehaviorBehavioralTests
{
    [Fact]
    public async Task LogsRequestName_OnCommand()
    {
        var logger = Substitute.For<ILogger<LoggingBehavior<LCmd, string>>>();
        var behavior = new LoggingBehavior<LCmd, string>(logger);
        RequestHandlerDelegate<string> next = ct => Task.FromResult("ok");

        var result = await behavior.Handle(new LCmd(), next, CancellationToken.None);

        result.Should().Be("ok");
        logger.Received().Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o!.ToString()!.Contains("LCmd")),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task LogsRequestName_OnQuery()
    {
        var logger = Substitute.For<ILogger<LoggingBehavior<LQry, string>>>();
        var behavior = new LoggingBehavior<LQry, string>(logger);
        RequestHandlerDelegate<string> next = ct => Task.FromResult("data");

        var result = await behavior.Handle(new LQry(), next, CancellationToken.None);

        result.Should().Be("data");
        logger.Received().Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o!.ToString()!.Contains("LQry")),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ReturnsHandlerResponse()
    {
        var logger = Substitute.For<ILogger<LoggingBehavior<LIntCmd, int>>>();
        var behavior = new LoggingBehavior<LIntCmd, int>(logger);
        RequestHandlerDelegate<int> next = ct => Task.FromResult(7);

        var result = await behavior.Handle(new LIntCmd(), next, CancellationToken.None);

        result.Should().Be(7);
    }
}
