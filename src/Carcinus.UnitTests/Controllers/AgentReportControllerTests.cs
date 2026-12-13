using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carcinus.Web.Controllers.Api;
using Carcinus.Web.Options;
using ErrorNotifier.Extensions.Logging;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Carcinus.UnitTests.Controllers;

public sealed class AgentReportControllerTests
{
    private readonly IHttpClientFactory _httpFactory = Substitute.For<IHttpClientFactory>();
    private readonly IOptionsMonitor<ErrorNotifierOptions> _options = Substitute.For<IOptionsMonitor<ErrorNotifierOptions>>();
    private readonly IOptionsMonitor<ErrorNotifierIntegrationOptions> _integrationOptions = Substitute.For<IOptionsMonitor<ErrorNotifierIntegrationOptions>>();
    private readonly ILogger<AgentReportController> _logger = Substitute.For<ILogger<AgentReportController>>();

    private AgentReportController CreateSut() => new(_httpFactory, _options, _integrationOptions, _logger);

    [Fact]
    public void ReportHealth_ReturnsOkWithInstructions()
    {
        _options.CurrentValue.Returns(new ErrorNotifierOptions { Endpoint = "https://errornotifier.com/api/log", ApiKey = "ensk_test" });
        _integrationOptions.CurrentValue.Returns(new ErrorNotifierIntegrationOptions { BrowserProjectKey = "enpk_test" });
        AgentReportController sut = CreateSut();
        IActionResult result = sut.ReportHealth();
        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task ReportProblem_WithValidPayload_SendsDotNetLogEnvelope()
    {
        _options.CurrentValue.Returns(new ErrorNotifierOptions
        {
            Endpoint = "https://errornotifier.com/api/log",
            ApiKey = "ensk_test",
            ServiceName = "Carcinus.Web",
            Environment = "production",
            Release = "v1.0.0-pre"
        });
        FakeHandler handler = new(HttpStatusCode.OK);
        HttpClient fakeClient = new(handler);
        _httpFactory.CreateClient("ErrorNotifier.Extensions.Logging").Returns(fakeClient);

        AgentReportController sut = CreateSut();
        IActionResult result = await sut.ReportProblem(new AgentProblemReport
        {
            AgentId = "test-agent",
            Summary = "Test issue"
        }, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        OkObjectResult ok = (OkObjectResult)result;
        String json = JsonSerializer.Serialize(ok.Value);
        json.Should().Contain("reportId");
        json.Should().Contain("forwarding_accepted");
        json.Should().NotContain("trackingUrl");

        JsonNode request = JsonNode.Parse(handler.LastBody!)!;
        request["entries"]![0]!["message"]!.GetValue<String>().Should().Be("Test issue");
        request["entries"]![0]!["properties"]!["agentId"]!.GetValue<String>().Should().Be("test-agent");
        handler.LastRequest!.Headers.Authorization!.Parameter.Should().Be("ensk_test");
    }

    [Fact]
    public async Task ReportProblem_WithNon2xxResponse_Returns503_Unconfirmed()
    {
        _options.CurrentValue.Returns(new ErrorNotifierOptions { Endpoint = "https://errornotifier.com/api/log", ApiKey = "ensk_test" });
        HttpClient fakeClient = new(new FakeHandler(HttpStatusCode.InternalServerError));
        _httpFactory.CreateClient("ErrorNotifier.Extensions.Logging").Returns(fakeClient);

        AgentReportController sut = CreateSut();
        IActionResult result = await sut.ReportProblem(new AgentProblemReport
        {
            AgentId = "test-agent",
            Summary = "Test issue"
        }, CancellationToken.None);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(503);
        String json = JsonSerializer.Serialize(((ObjectResult)result).Value);
        json.Should().Contain("forwarding_unconfirmed").And.NotContain("trackingUrl");
    }

    [Fact]
    public async Task ReportProblem_WithoutServerSecret_Returns503WithoutForwarding()
    {
        _options.CurrentValue.Returns(new ErrorNotifierOptions { Endpoint = "https://errornotifier.com/api/log" });
        FakeHandler handler = new(HttpStatusCode.OK);
        _httpFactory.CreateClient("ErrorNotifier.Extensions.Logging").Returns(new HttpClient(handler));

        AgentReportController sut = CreateSut();
        IActionResult result = await sut.ReportProblem(new AgentProblemReport
        {
            AgentId = "test-agent",
            Summary = "Test issue"
        }, CancellationToken.None);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(503);
        handler.LastRequest.Should().BeNull();
    }

    [Fact]
    public async Task ReportProblem_WithMissingAgentId_ReturnsBadRequest()
    {
        AgentReportController sut = CreateSut();
        IActionResult result = await sut.ReportProblem(new AgentProblemReport
        {
            AgentId = "",
            Summary = "Test"
        }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task ReportProblem_WithNullPayload_ReturnsBadRequest()
    {
        AgentReportController sut = CreateSut();
        IActionResult result = await sut.ReportProblem(null!, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        public HttpRequestMessage? LastRequest { get; private set; }
        public String? LastBody { get; private set; }

        public FakeHandler(HttpStatusCode status) => _status = status;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            LastRequest = r;
            LastBody = r.Content is null ? "" : await r.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(_status);
        }
    }
}
