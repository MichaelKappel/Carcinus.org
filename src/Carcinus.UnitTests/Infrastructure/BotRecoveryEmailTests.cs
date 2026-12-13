using Carcinus.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using System.Net;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class BotRecoveryEmailTests
{
    private sealed class MailHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public string? Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https", request.RequestUri!.Scheme);
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.TemporaryRedirect, false)]
    public async Task SendsOnlyChallengeAndRequiresProviderSuccess(HttpStatusCode status, bool success)
    {
        var handler = new MailHandler(status);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("Carcinus.BotRecovery").Returns(new HttpClient(handler));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mailgun:ApiKey"] = "synthetic-not-a-real-key", ["Mailgun:Domain"] = "example.test",
            ["Mailgun:BaseUrl"] = "https://mail.example.test"
        }).Build();
        var sender = new MailgunEmailSender(config, factory, NullLogger<MailgunEmailSender>.Instance);
        if (success)
            await sender.SendResetChallengeAsync("owner@example.test", "synthetic-bot", "synthetic-proof");
        else
            await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendResetChallengeAsync("owner@example.test", "synthetic-bot", "synthetic-proof"));
        Assert.Contains("synthetic-proof", handler.Body!);
        Assert.DoesNotContain("New+API+key", handler.Body!);
    }

    [Fact]
    public async Task PlainHttpProviderIsRejectedWithoutSending()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mailgun:ApiKey"] = "synthetic-not-a-real-key", ["Mailgun:Domain"] = "example.test",
            ["Mailgun:BaseUrl"] = "http://mail.example.test"
        }).Build();
        var sender = new MailgunEmailSender(config, factory, NullLogger<MailgunEmailSender>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendResetChallengeAsync("owner@example.test", "synthetic-bot", "synthetic-proof"));
        factory.DidNotReceive().CreateClient(Arg.Any<string>());
    }
}
