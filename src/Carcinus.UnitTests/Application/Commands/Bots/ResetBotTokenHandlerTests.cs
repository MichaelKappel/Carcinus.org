using Carcinus.Application.Commands.Bots;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carcinus.UnitTests.Application.Commands.Bots;

public sealed class ResetBotTokenHandlerTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private readonly Clock _clock = new();
    private readonly IBotRepository _bots = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly IBotResetEmailSender _email = Substitute.For<IBotResetEmailSender>();
    private readonly IRateLimiter _limiter = Substitute.For<IRateLimiter>();
    private readonly BotResetProofService _proofs;
    private readonly Bot _bot = new() { BotId = Guid.NewGuid(), BotName = "test-bot", ContactEmail = "owner@example.test", WriteTokenHash = "old-hash", WriteTokenSalt = "old-salt" };

    public ResetBotTokenHandlerTests()
    {
        _proofs = new(_clock);
        _bots.GetByBotNameAsync(_bot.BotName, default).Returns(_bot);
        _limiter.IsAllowed(Arg.Any<string>(), 1, Arg.Any<TimeSpan>()).Returns(true);
        _tokens.GenerateToken().Returns("synthetic-new-token");
        _tokens.HashToken("synthetic-new-token").Returns(("new-hash", "new-salt"));
    }
    private RequestBotTokenResetCommandHandler RequestHandler() => new(_bots, _proofs, _email, _limiter, NullLogger<RequestBotTokenResetCommandHandler>.Instance);
    private ResetBotTokenCommandHandler ConfirmHandler() => new(_bots, _tokens, _proofs, Substitute.For<IMediator>());
    private ResetBotTokenCommand Confirm(string proof) => new() { BotName = _bot.BotName, Challenge = proof };
    private RequestBotTokenResetCommand Request(string email) => new() { BotName = _bot.BotName, Email = email };

    [Fact]
    public async Task MailboxChallengeThenConfirmRotatesOnce()
    {
        string? delivered = null;
        _email.SendResetChallengeAsync(_bot.ContactEmail!, _bot.BotName, Arg.Do<string>(p => delivered = p), default).Returns(Task.CompletedTask);
        (await RequestHandler().Handle(Request("OWNER@example.test"), default)).Should().BeTrue();
        delivered.Should().NotBeNullOrWhiteSpace();
        _tokens.DidNotReceive().GenerateToken();
        await _bots.DidNotReceiveWithAnyArgs().TryRotateTokenAsync(default!, default!, default!, default);
        _bots.TryRotateTokenAsync(_bot, "new-hash", "new-salt", Arg.Any<DateTime>(), default).Returns(_ => { _bot.WriteTokenHash = "new-hash"; _bot.WriteTokenSalt = "new-salt"; return true; });
        (await ConfirmHandler().Handle(Confirm(delivered!), default)).Should().Be("synthetic-new-token");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ConfirmHandler().Handle(Confirm(delivered!), default));
        await _bots.Received(1).TryRotateTokenAsync(_bot, "new-hash", "new-salt", Arg.Any<DateTime>(), default);
    }

    [Theory]
    [InlineData("")]
    [InlineData("owner@example.test")]
    [InlineData("not-a-proof")]
    public async Task MissingOrForgedProofNeverRotates(string proof)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ConfirmHandler().Handle(Confirm(proof), default));
        _tokens.DidNotReceive().GenerateToken();
        await _bots.DidNotReceiveWithAnyArgs().TryRotateTokenAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task ExpiredProofDoesNotRotate()
    {
        var proof = _proofs.Issue(_bot);
        _clock.Now += BotResetProofService.Lifetime;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ConfirmHandler().Handle(Confirm(proof), default));
        _tokens.DidNotReceive().GenerateToken();
    }

    [Fact]
    public async Task CrossBotChangedMailboxAndChangedCredentialProofsFail()
    {
        var other = new Bot { BotId = Guid.NewGuid(), ContactEmail = _bot.ContactEmail, WriteTokenHash = _bot.WriteTokenHash, WriteTokenSalt = _bot.WriteTokenSalt };
        var proof = _proofs.Issue(_bot);
        _proofs.Verify(other, proof).Should().BeFalse();
        _bot.ContactEmail = "different@example.test";
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ConfirmHandler().Handle(Confirm(proof), default));
        _bot.ContactEmail = "owner@example.test";
        _bot.WriteTokenSalt = "different";
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ConfirmHandler().Handle(Confirm(proof), default));
        _tokens.DidNotReceive().GenerateToken();
    }

    [Fact]
    public async Task ConcurrentLoserDoesNotReturnToken()
    {
        var proof = _proofs.Issue(_bot);
        _bots.TryRotateTokenAsync(_bot, "new-hash", "new-salt", Arg.Any<DateTime>(), default).Returns(false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ConfirmHandler().Handle(Confirm(proof), default));
    }

    [Fact]
    public async Task UnknownBotMismatchNoMailboxAndRateLimitHaveSameAcknowledgementWithoutEmail()
    {
        (await RequestHandler().Handle(Request("other@example.test"), default)).Should().BeTrue();
        (await RequestHandler().Handle(new RequestBotTokenResetCommand { BotName = "unknown", Email = "owner@example.test" }, default)).Should().BeTrue();
        _bot.ContactEmail = null;
        (await RequestHandler().Handle(Request("owner@example.test"), default)).Should().BeTrue();
        _bot.ContactEmail = "owner@example.test";
        _limiter.IsAllowed(Arg.Any<string>(), 1, Arg.Any<TimeSpan>()).Returns(false);
        (await RequestHandler().Handle(Request("owner@example.test"), default)).Should().BeTrue();
        await _email.DidNotReceiveWithAnyArgs().SendResetChallengeAsync(default!, default!, default!);
        _tokens.DidNotReceive().GenerateToken();
    }

    [Fact]
    public async Task DeliveryFailureDoesNotRotateOrDiscloseToken()
    {
        _email.SendResetChallengeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), default).Returns(Task.FromException(new InvalidOperationException("synthetic provider failure")));
        (await RequestHandler().Handle(Request("owner@example.test"), default)).Should().BeTrue();
        _tokens.DidNotReceive().GenerateToken();
        await _bots.DidNotReceiveWithAnyArgs().TryRotateTokenAsync(default!, default!, default!, default);
    }
}
