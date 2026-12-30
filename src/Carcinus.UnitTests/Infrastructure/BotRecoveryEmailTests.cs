using Carcinus.Application.Commands.Bots;
using Carcinus.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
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

    private readonly WrittenDown<MailgunEmailSender> log = new();

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.TemporaryRedirect, false)]
    public async Task SendsOnlyChallengeAndRequiresProviderSuccess(HttpStatusCode status, bool success)
    {
        MailHandler handler = new MailHandler(status);
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("Carcinus.BotRecovery").Returns(new HttpClient(handler));
        IConfigurationRoot config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mailgun:ApiKey"] = "synthetic-not-a-real-key", ["Mailgun:Domain"] = "example.test",
            ["Mailgun:BaseUrl"] = "https://mail.example.test"
        }).Build();
        MailgunEmailSender sender = new MailgunEmailSender(config, factory, log);
        if (success)
            await sender.SendResetChallengeAsync("owner@example.test", "synthetic-bot", "synthetic-proof");
        else
            await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendResetChallengeAsync("owner@example.test", "synthetic-bot", "synthetic-proof"));
        Assert.Equal(success ? "" : $"Recovery mail was not sent: the mail provider answered {(int)status}.", log.Text);
        Assert.Contains("synthetic-proof", handler.Body!);
        Assert.DoesNotContain("New+API+key", handler.Body!);
        // The mail names the time that the proof really lasts.
        Assert.Contains($"expires+in+{BotResetProofService.Lifetime.TotalMinutes}+minutes", handler.Body!);
        Assert.InRange(BotResetProofService.Lifetime, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task PlainHttpProviderIsRejectedWithoutSending()
    {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        IConfigurationRoot config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mailgun:ApiKey"] = "synthetic-not-a-real-key", ["Mailgun:Domain"] = "example.test",
            ["Mailgun:BaseUrl"] = "http://mail.example.test"
        }).Build();
        MailgunEmailSender sender = new MailgunEmailSender(config, factory, log);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendResetChallengeAsync("owner@example.test", "synthetic-bot", "synthetic-proof"));
        factory.DidNotReceive().CreateClient(Arg.Any<string>());
        Assert.Contains("no plain HTTPS address", log.Text);
    }
}
