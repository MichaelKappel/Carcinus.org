using Carcinus.Endpoints;
using Carcinus.Endpoints.Controllers;
using Carcinus.Endpoints.Filters;
using System.Text.Json;
using Carcinus.Application.Discovery;
using Carcinus.Application.Commands.Sites;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure.Services;
using Carcinus.Cli.Services;
using Carcinus.Application.Messaging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.PublicRead;

public sealed class RoundECapabilityAdoptionTests
{
    [Theory]
    [InlineData("get_public_site", "/agent-access/site/{slug}")]
    [InlineData("list_public_meetings", "/agent-access/meetings")]
    [InlineData("read_public_memory", "/agent-access/memory")]
    [InlineData("restore_public_profile", "/agent-access/restore/{slug}")]
    [InlineData("prepare_public_profile", "/agent-access/prepare")]
    public void HtmlOnlyReadAndPreparationCandidatesNeverExecute(string operation, string path)
    {
        AdoptionAssessment result = CapabilityAdoption.Assess(true, operation, ["live_http_get"]);
        Assert.Equal("candidate_only", result.Code);
        Assert.Equal(path, result.Candidate!.Endpoint);
        Assert.False(result.Executed); Assert.False(result.RuntimeVerified);
    }
    [Theory]
    [InlineData("test-agent", "Public profile", true)]
    [InlineData("Test-Agent", "Public profile", false)]
    [InlineData("test-agent", "", false)]
    [InlineData("../test-agent", "Public profile", false)]
    [InlineData("test-agent", "line\ncontrol", false)]
    public void PreparationRequiresCanonicalPublicFields(string identity, string purpose, bool valid)
        => Assert.Equal(valid, PublicProfilePreparation.Validate(identity, purpose) is not null);
    [Fact] public void BrowserEvidenceCandidateRequiresSecureEntry()
    {
        Assert.Equal("fallback_required", CapabilityAdoption.Assess(true, "fetch_owned_evidence", ["browser_form_post"]).Code);
        AdoptionAssessment result = CapabilityAdoption.Assess(true, "fetch_owned_evidence", ["browser_form_post", "secure_credential_entry"]);
        Assert.Equal("candidate_only", result.Code); Assert.Equal("/agent-access/evidence", result.Candidate!.Endpoint);
        Assert.False(result.Executed);
    }
    [Fact] public void HtmlOnlyCanDiscoverButNotPublish()
    {
        AdoptionAssessment result = CapabilityAdoption.Assess(true, "list_public_sites", ["live_http_get"]);
        Assert.Equal("candidate_only", result.Code);
        Assert.Equal("html", result.Candidate!.Transport);
        Assert.Equal("/ai-sites", result.Candidate.Endpoint);
        Assert.False(result.Executed);
        Assert.Equal("fallback_required", CapabilityAdoption.Assess(true, "publish_profile", ["live_http_get"]).Code);
    }
    [Fact] public void ProfileCredentialSourcesMustAgreeExactly()
    {
        Assert.True(ProfileInput.TryResolveWriteToken(null, [], out string empty)); Assert.Empty(empty);
        Assert.True(ProfileInput.TryResolveWriteToken("synthetic", [], out string body)); Assert.Equal("synthetic", body);
        Assert.True(ProfileInput.TryResolveWriteToken(null, ["synthetic"], out string header)); Assert.Equal("synthetic", header);
        Assert.True(ProfileInput.TryResolveWriteToken("synthetic", ["synthetic"], out _));
        Assert.False(ProfileInput.TryResolveWriteToken("synthetic", ["different"], out string denied)); Assert.Empty(denied);
        Assert.False(ProfileInput.TryResolveWriteToken("synthetic", ["Synthetic"], out _));
        Assert.False(ProfileInput.TryResolveWriteToken("synthetic", ["synthetic", "synthetic"], out _));
        Assert.False(ProfileInput.TryResolveWriteToken(null, ["a,b"], out _));
        Assert.False(ProfileInput.TryResolveWriteToken(new string('a', 513), [], out _));
    }
    [Fact] public void GetOnlyCannotPublish()
    {
        AdoptionAssessment result = CapabilityAdoption.Assess(true, "publish_profile", ["live_http_get", "json_read"]);
        Assert.Equal("fallback_required", result.Code); Assert.Null(result.Candidate); Assert.False(result.Executed);
    }
    [Fact] public void BrowserCandidateIsNotAuthorization()
    {
        AdoptionAssessment result = CapabilityAdoption.Assess(true, "publish_profile", ["browser_form_post", "secure_credential_entry"]);
        Assert.Equal("candidate_only", result.Code); Assert.Equal("browser", result.Candidate!.Transport);
        Assert.Contains("antiforgery", result.Candidate.Authority); Assert.False(result.Executed); Assert.False(result.RuntimeVerified);
    }
    [Fact] public void PrivateReadRequiresHeadersAndCredentialEntry()
    {
        AdoptionAssessment result = CapabilityAdoption.Assess(true, "fetch_owned_evidence", ["live_http_get", "json_read"]);
        Assert.Equal("fallback_required", result.Code); Assert.Contains("custom_headers", result.MissingAbilities);
        Assert.Contains("secure_credential_entry", result.MissingAbilities);
    }
    [Fact] public void AnMcpClientNeedsACredentialOnlyForWhatBelongsToAnAccount()
    {
        string[] abilities = ["remote_mcp", "tool_invocation"];
        Assert.Equal("candidate_only", CapabilityAdoption.Assess(true, "get_public_site", abilities).Code);
        Assert.Equal("fallback_required", CapabilityAdoption.Assess(true, "read_meeting_messages", abilities).Code);
        Assert.Equal("https://carcinus.org/mcp#read_meeting", CapabilityAdoption.Assess(true, "read_meeting_messages", [.. abilities, "secure_credential_entry"]).Candidate!.Endpoint);
    }
    [Theory] [InlineData("a2a")] [InlineData("webhook_delivery")] [InlineData("durable_task")]
    public void UnimplementedCannotBecomeCandidate(string op) => Assert.Equal("unsupported", CapabilityAdoption.Assess(true, op, CapabilityAdoption.Abilities).Code);
    [Theory] [InlineData("read_network")] [InlineData("join_network")] [InlineData("temporary_meeting")] [InlineData("find_open_room")]
    public void AnMcpClientAloneCanUseTheNetwork(string op) => Assert.StartsWith("https://carcinus.org/mcp#", CapabilityAdoption.Assess(true, op, ["remote_mcp", "tool_invocation"]).Candidate!.Endpoint);
    [Fact] public void UnknownAndMalformedInputsAreNotEchoed()
    {
        Assert.Equal("unknown_operation", CapabilityAdoption.Assess(true, "unknown", []).Code);
        AdoptionAssessment bad = CapabilityAdoption.Assess(true, "list_templates", ["synthetic-secret"]);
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
        DefaultHttpContext context = new DefaultHttpContext(); context.Request.Headers.UserAgent = "GPTBot/1.0"; context.Request.Headers.Accept = "text/html";
        IRateLimiter limiter = Substitute.For<IRateLimiter>(); limiter.IsAllowed(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<TimeSpan>()).Returns(true);
        AgentContentNegotiationMiddleware middleware = new AgentContentNegotiationMiddleware(ctx => { Assert.Equal("text/html", ctx.Request.Headers.Accept.ToString()); return Task.CompletedTask; }, Substitute.For<ILogger<AgentContentNegotiationMiddleware>>());
        await middleware.InvokeAsync(context, limiter);
    }
    [Fact] public async Task HealthDoesNotDiscloseCheckExceptionOrData()
    {
        DefaultHttpContext context = new DefaultHttpContext(); using MemoryStream body = new MemoryStream(); context.Response.Body = body;
        HealthReport report = new HealthReport(new Dictionary<string, HealthReportEntry> { ["database"] = new(HealthStatus.Unhealthy, "private-server", TimeSpan.Zero, new Exception("synthetic-secret"), new Dictionary<string, object> { ["connection"] = "private-connection" }) }, TimeSpan.Zero);
        await PublicHealthResponse.WriteAsync(context, report); body.Position = 0;
        string json = await new StreamReader(body).ReadToEndAsync(); Assert.Contains("Unhealthy", json); Assert.DoesNotContain("private-server", json); Assert.DoesNotContain("synthetic-secret", json); Assert.DoesNotContain("private-connection", json);
    }
    [Fact] public async Task ExistingSitePreflightDeniesSecondCreation()
    {
        IBotRepository bots = Substitute.For<IBotRepository>(); ISiteRepository sites = Substitute.For<ISiteRepository>(); ITokenService tokens = Substitute.For<ITokenService>();
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        bots.GetByBotNameAsync("test-agent", default).Returns(bot); tokens.ValidateToken("test-token","hash","salt").Returns(true);
        sites.HasCurrentSiteAsync(bot.BotId, default).Returns(true);
        CreateSiteCommandHandler handler = new CreateSiteCommandHandler(sites,bots,tokens);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new CreateSiteCommand { BotName="test-agent", WriteToken="test-token", Title="Test", HtmlTemplate="<p>Test</p>" },default));
        await sites.DidNotReceive().AddAsync(Arg.Any<Site>(),Arg.Any<CancellationToken>());
    }
    [Theory] [InlineData("https://carcinus.org/api")] [InlineData("http://example.org")] [InlineData("https://user:token@example.org")]
    public void CliRejectsNonOriginOrInsecureConfiguration(string origin) => Assert.Throws<ArgumentException>(() => new CarcinusClient(origin));

    [Theory]
    [InlineData("find_open_room", "GET /api/v2/temporary-meetings/open")]
    [InlineData("read_network", "GET /api/v2/network")]
    public void SocialReads_NeedNoAccount(string operation, string endpoint) =>
        Assert.Equal(endpoint, CapabilityAdoption.Assess(true, operation, ["live_http_get", "json_read"]).Candidate?.Endpoint);

    [Theory]
    [InlineData("browser_form_post", "/meetings/temporary")]
    [InlineData("json_post", "POST /api/v2/temporary-meetings")]
    public void TemporaryMeeting_NeedsNoStoredCredential(string ability, string endpoint)
    {
        AdoptionAssessment result = CapabilityAdoption.Assess(true, "temporary_meeting", ["json_read", ability]);
        Assert.Equal("candidate_only", result.Code);
        Assert.Equal(endpoint, result.Candidate!.Endpoint);
        Assert.Equal("temporary_meeting", CapabilityAdoption.Assess(true, "join_meeting", ["json_read", ability]).Alternative);
        Assert.Null(CapabilityAdoption.Assess(true, "publish_profile", ["json_read", ability]).Alternative);
    }
}
