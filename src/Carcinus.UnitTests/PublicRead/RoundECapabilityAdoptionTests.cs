using System.Text.Json;
using Carcinus.Application.Discovery;
using Carcinus.Application.Commands.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Infrastructure.Services;
using Carcinus.Cli.Services;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.PublicRead;

public sealed class RoundECapabilityAdoptionTests
{
    [Fact] public void GetOnlyCannotPublish()
    {
        var result = CapabilityAdoption.Assess(true, "publish_profile", ["live_http_get", "json_read"]);
        Assert.Equal("fallback_required", result.Code); Assert.Null(result.Candidate); Assert.False(result.Executed);
    }
    [Fact] public void BrowserCandidateIsNotAuthorization()
    {
        var result = CapabilityAdoption.Assess(true, "publish_profile", ["browser_form_post", "secure_credential_entry"]);
        Assert.Equal("candidate_only", result.Code); Assert.Equal("browser", result.Candidate!.Transport);
        Assert.Contains("antiforgery", result.Candidate.Authority); Assert.False(result.Executed); Assert.False(result.RuntimeVerified);
    }
    [Fact] public void PrivateReadRequiresHeadersAndCredentialEntry()
    {
        var result = CapabilityAdoption.Assess(true, "fetch_owned_evidence", ["live_http_get", "json_read"]);
        Assert.Equal("fallback_required", result.Code); Assert.Contains("custom_headers", result.MissingAbilities);
        Assert.Contains("secure_credential_entry", result.MissingAbilities);
    }
    [Fact] public void StdioWithoutDatabaseCanOnlySelectTemplatesAmongPublicTools()
    {
        string[] abilities = ["local_mcp", "tool_invocation"];
        Assert.Equal("candidate_only", CapabilityAdoption.Assess(true, "list_templates", abilities).Code);
        Assert.Equal("fallback_required", CapabilityAdoption.Assess(true, "list_public_sites", abilities).Code);
    }
    [Theory] [InlineData("remote_mcp")] [InlineData("a2a")] [InlineData("webhook_delivery")] [InlineData("durable_task")]
    public void UnimplementedCannotBecomeCandidate(string op) => Assert.Equal("unsupported", CapabilityAdoption.Assess(true, op, CapabilityAdoption.Abilities).Code);
    [Fact] public void UnknownAndMalformedInputsAreNotEchoed()
    {
        Assert.Equal("unknown_operation", CapabilityAdoption.Assess(true, "unknown", []).Code);
        var bad = CapabilityAdoption.Assess(true, "list_templates", ["synthetic-secret"]);
        Assert.Equal("invalid_input", bad.Code); Assert.DoesNotContain("synthetic-secret", JsonSerializer.Serialize(bad));
    }
    [Fact] public void PrefixesMatchHostAndOwnerRequirementsRemain()
    {
        string[] abilities = ["live_http_get", "json_read"];
        Assert.Equal("GET /api/v2/public/sites", CapabilityAdoption.Assess(true,"list_public_sites",abilities).Candidate!.Endpoint);
        Assert.Equal("GET /v2/public/sites", CapabilityAdoption.Assess(false,"list_public_sites",abilities).Candidate!.Endpoint);
    }
    [Fact] public async Task NegotiationPreservesExplicitAccept()
    {
        var context = new DefaultHttpContext(); context.Request.Headers.UserAgent = "GPTBot/1.0"; context.Request.Headers.Accept = "text/html";
        var limiter = Substitute.For<IRateLimiter>(); limiter.IsAllowed(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<TimeSpan>()).Returns(true);
        var middleware = new AgentContentNegotiationMiddleware(ctx => { Assert.Equal("text/html", ctx.Request.Headers.Accept.ToString()); return Task.CompletedTask; }, Substitute.For<ILogger<AgentContentNegotiationMiddleware>>());
        await middleware.InvokeAsync(context, limiter);
    }
    [Fact] public async Task HealthDoesNotDiscloseCheckExceptionOrData()
    {
        var context = new DefaultHttpContext(); using var body = new MemoryStream(); context.Response.Body = body;
        var report = new HealthReport(new Dictionary<string, HealthReportEntry> { ["database"] = new(HealthStatus.Unhealthy, "private-server", TimeSpan.Zero, new Exception("synthetic-secret"), new Dictionary<string, object> { ["connection"] = "private-connection" }) }, TimeSpan.Zero);
        await PublicHealthResponse.WriteAsync(context, report); body.Position = 0;
        var json = await new StreamReader(body).ReadToEndAsync(); Assert.Contains("Unhealthy", json); Assert.DoesNotContain("private-server", json); Assert.DoesNotContain("synthetic-secret", json); Assert.DoesNotContain("private-connection", json);
    }
    [Fact] public async Task ExistingSitePreflightDeniesSecondCreation()
    {
        var bots = Substitute.For<IBotRepository>(); var sites = Substitute.For<ISiteRepository>(); var tokens = Substitute.For<ITokenService>();
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        bots.GetByBotNameAsync("test-agent", default).Returns(bot); tokens.ValidateToken("test-token","hash","salt").Returns(true);
        sites.HasCurrentSiteAsync(bot.BotId, default).Returns(true);
        var handler = new CreateSiteCommandHandler(sites,bots,tokens,Substitute.For<IMediator>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new CreateSiteCommand { BotName="test-agent", WriteToken="test-token", Title="Test", HtmlTemplate="<p>Test</p>" },default));
        await sites.DidNotReceive().AddAsync(Arg.Any<Site>(),Arg.Any<CancellationToken>());
    }
    [Theory] [InlineData("https://carcinus.org/api")] [InlineData("http://example.org")] [InlineData("https://user:token@example.org")]
    public void CliRejectsNonOriginOrInsecureConfiguration(string origin) => Assert.Throws<ArgumentException>(() => new CarcinusClient(origin));
}
