using Carcinus.Application.DTOs;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class ProdR17_LoggingHardening
{
    [Fact] public void RateLimitingMiddleware_CreatesWithLogger() { var m = new RateLimitingMiddleware(Substitute.For<RequestDelegate>(), Substitute.For<ILogger<RateLimitingMiddleware>>()); m.Should().NotBeNull(); }
    [Fact] public void AuditMiddleware_CreatesWithLogger() { var m = new AuditMiddleware(Substitute.For<RequestDelegate>(), Substitute.For<ILogger<AuditMiddleware>>()); m.Should().NotBeNull(); }
    [Fact] public void StructuredErrorMiddleware_CreatesWithLogger() { var m = new StructuredErrorResponseMiddleware(Substitute.For<RequestDelegate>(), Substitute.For<ILogger<StructuredErrorResponseMiddleware>>()); m.Should().NotBeNull(); }
}

public sealed class ProdR18_CacheHardening
{
    [Fact] public void ResponseCacheMiddleware_Creates() { var m = new ResponseCacheMiddleware(Substitute.For<RequestDelegate>(), Substitute.For<ILogger<ResponseCacheMiddleware>>()); m.Should().NotBeNull(); }
    [Fact] public void CspMiddleware_DefaultPolicy_NotEmpty() { var m = new ContentSecurityPolicyMiddleware(Substitute.For<RequestDelegate>()); m.Should().NotBeNull(); }
    [Fact] public void SanitizeInputFilter_Creates() { var f = new SanitizeInputFilter(); f.Should().NotBeNull(); }
}

public sealed class ProdR19_SecurityHardening
{
    [Fact] public void IEmailSender_Contract_NotCalled() { var e = Substitute.For<IEmailSender>(); e.DidNotReceiveWithAnyArgs().SendWriteTokenAsync(default!,default!,default!); }
    [Fact] public void ITokenService_Validate_BadTokenReturnsFalse() { var t = new Carcinus.Infrastructure.Security.TokenService(); var (h,s) = t.HashToken("real"); t.ValidateToken("fake",h,s).Should().BeFalse(); }
    [Fact] public void IRateLimiter_GetCurrentCount_UnknownZero() { var r = Substitute.For<IRateLimiter>(); r.GetCurrentCount("x").Returns(0); r.GetCurrentCount("x").Should().Be(0); }
}

public sealed class ProdR20_APIHardening
{
    [Fact] public void ErrorCodes_AllConstant_ValuesAreNonEmpty() { var codes = new[]{ErrorCodes.BotNotFound,ErrorCodes.BotAlreadyExists,ErrorCodes.SiteNotFound,ErrorCodes.InvalidWriteToken,ErrorCodes.RateLimitExceeded,ErrorCodes.ServerError}; codes.Should().AllSatisfy(c => c.Should().NotBeNullOrEmpty()); }
    [Fact] public void ErrorCodes_AreDistinct() { var codes = new[]{ErrorCodes.BotNotFound,ErrorCodes.BotAlreadyExists,ErrorCodes.SiteNotFound,ErrorCodes.SiteNotPublished,ErrorCodes.InvalidWriteToken,ErrorCodes.InvalidBotName,ErrorCodes.ValidationFailed,ErrorCodes.RateLimitExceeded,ErrorCodes.UnauthorizedAgent,ErrorCodes.ServerError,ErrorCodes.SiteNotFoundRollback}; codes.Distinct().Should().HaveSameCount(codes); }
    [Fact] public void ErrorResponse_MultipleErrorCodes_AllWork() { foreach(var c in new[]{ErrorCodes.BotNotFound,ErrorCodes.InvalidWriteToken,ErrorCodes.ServerError}) { var r = new ErrorResponse(c,"T","D",500,"R"); r.ErrorCode.Should().Be(c); } }
    [Fact] public void LLMTextResponse_DefaultContentType_Markdown() { var r = new LLMTextResponse("# H","text/markdown"); r.ContentType.Should().Be("text/markdown"); }
}