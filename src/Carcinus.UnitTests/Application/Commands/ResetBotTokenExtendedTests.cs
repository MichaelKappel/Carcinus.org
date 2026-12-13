using Carcinus.Application.Commands.Bots;
using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class ResetBotTokenExtendedTests
{
    [Fact]
    public void TamperingAndProcessRestartInvalidateProof()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), ContactEmail = "owner@example.test", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        var service = new BotResetProofService(TimeProvider.System);
        var proof = service.Issue(bot);
        service.Verify(bot, proof).Should().BeTrue();
        service.Verify(bot, proof[..^1] + (proof[^1] == 'A' ? "B" : "A")).Should().BeFalse();
        new BotResetProofService(TimeProvider.System).Verify(bot, proof).Should().BeFalse();
    }
}
