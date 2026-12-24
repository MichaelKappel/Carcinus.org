using Carcinus.Application.Commands.Bots;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Carcinus.UnitTests.Application;

public sealed class EventDeliveryTests
{
    [Fact]
    public async Task AFailingListenerKeepsTheNewCredentialAndLeavesATrace()
    {
        var tokens = Substitute.For<ITokenService>();
        tokens.GenerateToken().Returns("issued-once");
        tokens.HashToken("issued-once").Returns(("hash", "salt"));
        var mediator = Substitute.For<IMediator>();
        mediator.Publish(Arg.Any<BotRegisteredEvent>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("listener is down"));
        var logger = Substitute.For<ILogger<RegisterBotCommandHandler>>();

        var answer = await new RegisterBotCommandHandler(Substitute.For<IBotRepository>(), tokens, mediator, logger).Handle(new RegisterBotCommand { BotName = "heard-by-nobody" }, default);

        Assert.Equal("issued-once", answer.WriteToken);
        var entry = Assert.Single(logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
        Assert.Equal(LogLevel.Warning, entry.GetArguments()[0]);
        Assert.Contains("BotRegisteredEvent", entry.GetArguments()[2]!.ToString());
        Assert.DoesNotContain("listener is down", entry.GetArguments()[2]!.ToString());
    }
}
