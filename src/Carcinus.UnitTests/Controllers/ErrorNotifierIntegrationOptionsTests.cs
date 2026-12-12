using Carcinus.Web.Options;
using FluentAssertions;

namespace Carcinus.UnitTests.Controllers;

public sealed class ErrorNotifierIntegrationOptionsTests
{
    [Fact]
    public void ToClientOptions_WithoutProjectKey_DisablesBrowserSdk()
    {
        ErrorNotifierBrowserClientOptions client = new ErrorNotifierIntegrationOptions().ToClientOptions();

        client.Enabled.Should().BeFalse();
    }

    [Fact]
    public void ToClientOptions_WithProjectKey_UsesErrorNotifierEndpoints()
    {
        ErrorNotifierBrowserClientOptions client = new ErrorNotifierIntegrationOptions
        {
            BrowserProjectKey = "enpk_test",
            Release = "v1.0.0-pre"
        }.ToClientOptions();

        client.Enabled.Should().BeTrue();
        client.ProjectKey.Should().Be("enpk_test");
        client.Endpoint.Should().Be("https://errornotifier.com/wp-json/errornotifier/v1/store");
        client.VerificationEndpoint.Should().Be("https://errornotifier.com/wp-json/errornotifier/v1/sdk-verify");
        client.Release.Should().Be("v1.0.0-pre");
    }

    [Fact]
    public void ToClientOptions_NormalizesLegacyPageStatsDetail()
    {
        ErrorNotifierBrowserClientOptions client = new ErrorNotifierIntegrationOptions
        {
            BrowserProjectKey = "enpk_test",
            BrowserPageStatsDetail = "full-url"
        }.ToClientOptions();

        client.PageStatsDetail.Should().Be("url");
    }
}
