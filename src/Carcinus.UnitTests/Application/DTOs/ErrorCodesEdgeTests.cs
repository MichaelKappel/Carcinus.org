using Carcinus.Application.DTOs;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.DTOs;

public sealed class ErrorCodesEdgeTests
{
    [Fact] public void BotNotFound_HasValue() { ErrorCodes.BotNotFound.Should().Be("BOT_NOT_FOUND"); }
    [Fact] public void BotAlreadyExists_HasValue() { ErrorCodes.BotAlreadyExists.Should().Be("BOT_ALREADY_EXISTS"); }
    [Fact] public void InvalidWriteToken_HasValue() { ErrorCodes.InvalidWriteToken.Should().Be("INVALID_WRITE_TOKEN"); }
    [Fact] public void ValidationFailed_HasValue() { ErrorCodes.ValidationFailed.Should().Be("VALIDATION_FAILED"); }
    [Fact] public void UnauthorizedAgent_HasValue() { ErrorCodes.UnauthorizedAgent.Should().Be("UNAUTHORIZED_AGENT"); }
}