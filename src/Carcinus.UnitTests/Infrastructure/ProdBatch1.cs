using Carcinus.Application.DTOs;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class ProdR1_ErrorCodesHardening
{
    [Fact] public void AllCodes_NotEmpty() { ErrorCodes.BotNotFound.Should().NotBeEmpty(); ErrorCodes.BotAlreadyExists.Should().NotBeEmpty(); ErrorCodes.SiteNotFound.Should().NotBeEmpty(); ErrorCodes.SiteNotPublished.Should().NotBeEmpty(); ErrorCodes.InvalidWriteToken.Should().NotBeEmpty(); ErrorCodes.InvalidBotName.Should().NotBeEmpty(); ErrorCodes.ValidationFailed.Should().NotBeEmpty(); ErrorCodes.RateLimitExceeded.Should().NotBeEmpty(); ErrorCodes.UnauthorizedAgent.Should().NotBeEmpty(); ErrorCodes.ServerError.Should().NotBeEmpty(); ErrorCodes.SiteNotFoundRollback.Should().NotBeEmpty(); }
    [Fact] public void ErrorResponse_FullConstructor() { var r = new ErrorResponse("C","T","D",500,"R",new()); r.ErrorCode.Should().Be("C"); r.ValidationErrors.Should().NotBeNull(); }
    [Fact] public void ErrorResponse_NullValidationErrors_IsNull() { var r = new ErrorResponse("C","T","D",400,null,null); r.ValidationErrors.Should().BeNull(); }
    [Fact] public void ErrorResponse_404StatusCode_Is404() { new ErrorResponse("NF","Not Found","x",404).StatusCode.Should().Be(404); }
    [Fact] public void ErrorResponse_429StatusCode_Is429() { new ErrorResponse("RL","RateLimit","x",429).StatusCode.Should().Be(429); }
}

public sealed class ProdR2_TokenHardening
{
    readonly Carcinus.Infrastructure.Security.TokenService _sut = new();

    [Fact] public void GenerateToken_MultipleUnique() { var t1 = _sut.GenerateToken(); var t2 = _sut.GenerateToken(); var t3 = _sut.GenerateToken(); t1.Should().NotBe(t2); t2.Should().NotBe(t3); t1.Should().NotBe(t3); }
    [Fact] public void GenerateToken_NoSpecialChars() { var t = _sut.GenerateToken(); t.Should().NotContain("+").And.NotContain("/").And.NotContain("="); }
    [Fact] public void HashToken_DifferentTokensDifferentHashes() { var (h1,_)=_sut.HashToken("a"); var (h2,_)=_sut.HashToken("b"); h1.Should().NotBe(h2); }
    [Fact] public void ValidateToken_CaseSensitive() { var (h,s) = _sut.HashToken("TOKEN"); _sut.ValidateToken("token",h,s).Should().BeFalse(); }
    [Fact] public void ValidateToken_EmptyToken_Fails() { var (h,s) = _sut.HashToken("real"); _sut.ValidateToken("",h,s).Should().BeFalse(); }
}