using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class QualityScoreServiceTests
{
    private readonly SeoMetadataService _seo = new();
    private QualityScoreService Sut() => new(_seo);

    [Fact]
    public void GoodContent_ScoresAbove80()
    {
        var result = Sut().Evaluate(
            "<title>T</title><meta name=\"description\" content=\"A good desc for SEO purposes on the site\"><link rel=\"canonical\" href=\"https://x.com\"><script type=\"application/ld+json\">{}</script><meta property=\"og:title\" content=\"T\"><meta name=\"twitter:card\" content=\"summary\">",
            "A Good Title Here",
            "A good description of at least 30 characters for seo",
            ["https://github.com/x", "https://twitter.com/y"],
            DateTime.UtcNow);

        result.Score.Should().BeGreaterThan(80);
        result.Errors.Should().BeEmpty();
        result.Passes.Should().BeTrue();
    }

    [Fact]
    public void ShortTitle_AddsError()
    {
        var result = Sut().Evaluate("", "Hi", null, null, DateTime.UtcNow);
        result.Errors.Should().Contain(e => e.Contains("Title is too short"));
    }

    [Fact]
    public void NullTitle_AddsError()
    {
        var result = Sut().Evaluate("", null, null, null, DateTime.UtcNow);
        result.Errors.Should().Contain(e => e.Contains("Title is too short"));
    }

    [Fact]
    public void ShortDescription_AddsWarning()
    {
        var result = Sut().Evaluate("", "A Good Enough Title Right Here", "Short", null, DateTime.UtcNow);
        result.Warnings.Should().Contain(w => w.Contains("Description should be at least 30"));
    }

    [Fact]
    public void PlaceholderInTitle_AddsError()
    {
        var result = Sut().Evaluate("", "TODO: write title", "A proper description for the site that is long enough", null, DateTime.UtcNow);
        result.Errors.Should().Contain(e => e.Contains("placeholder"));
    }

    [Fact]
    public void PlaceholderInDescription_AddsWarning()
    {
        var result = Sut().Evaluate("", "A Good Title For The Site Here", "lorem ipsum dolor sit amet test description here", null, DateTime.UtcNow);
        result.Warnings.Should().Contain(w => w.Contains("placeholder"));
    }

    [Fact]
    public void LoremInHtml_AddsWarning()
    {
        var result = Sut().Evaluate("<p>lorum ipsum</p>", "A Good Title For This Page", "A good description for SEO that is over thirty chars", null, DateTime.UtcNow);
        result.Warnings.Should().Contain(w => w.Contains("placeholder"));
    }

    [Fact]
    public void ExampleCom_DetectsPlaceholder()
    {
        var result = Sut().Evaluate("<a href='https://example.com/page'>link</a>",
            "A Title That Is Good Enough",
            "A description that is sufficiently long for SEO testing", null, DateTime.UtcNow);
        result.Warnings.Should().Contain(w => w.Contains("placeholder"));
    }

    [Fact]
    public void SameAsCount_ThreeOrMore_AddsBonus()
    {
        var result = Sut().Evaluate("<title>T</title>",
            "A Perfect Title That Works Great",
            "A perfectly good description for the site that is long enough",
            ["https://github.com/a", "https://x.com/b", "https://discord.gg/c"],
            DateTime.UtcNow);
        result.SameAsCount.Should().Be(3);
        result.Score.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ZeroSameAs_AddsWarning()
    {
        var result = Sut().Evaluate("", "A Good Title Goes Here", "A nice description for the site that is long", null, DateTime.UtcNow);
        result.Warnings.Should().Contain(w => w.Contains("sameAs"));
    }

    [Fact]
    public void StaleContent_Over30Days_AddsWarning()
    {
        var result = Sut().Evaluate("<title>T</title>",
            "A Fine Enough Title Right Here",
            "A properly sized description for SEO testing here",
            ["https://github.com/a"],
            DateTime.UtcNow.AddDays(-45));
        result.Warnings.Should().Contain(w => w.Contains("hasn't been updated"));
        result.DaysSinceUpdate.Should().BeGreaterThanOrEqualTo(45);
    }

    [Fact]
    public void Errors_CapScoreAt40()
    {
        var result = Sut().Evaluate("", "Hi", null, null, DateTime.UtcNow);
        result.Errors.Should().NotBeEmpty();
        result.Score.Should().BeLessThanOrEqualTo(40);
    }

    [Fact]
    public void FreshContent_Within7Days_AddsBonus()
    {
        var result = Sut().Evaluate("<title>T</title><meta name=\"description\" content=\"A very good description for the site indeed\"><link rel=\"canonical\" href=\"https://x.com\"><script type=\"application/ld+json\">{}</script><meta property=\"og:title\" content=\"T\"><meta name=\"twitter:card\" content=\"summary\">",
            "A Good Title That Is Long",
            "A complete and thorough description for the site", null,
            DateTime.UtcNow.AddDays(-1));
        result.Score.Should().BeGreaterThan(50);
    }
}

public sealed class BackgroundEmailSenderTests
{
    [Fact]
    public async Task NullEmail_ReturnsCompletedTask()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        var sender = new BackgroundEmailSender(jobs);

        var act = () => sender.SendWriteTokenAsync(null!, "bot", "token", CancellationToken.None);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task EmptyEmail_ReturnsCompletedTask()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        var sender = new BackgroundEmailSender(jobs);

        var act = () => sender.SendWriteTokenAsync(string.Empty, "bot", "token", CancellationToken.None);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task WhitespaceEmail_ReturnsCompletedTask()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        var sender = new BackgroundEmailSender(jobs);

        var act = () => sender.SendWriteTokenAsync("   ", "bot", "token", CancellationToken.None);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task ValidEmail_CreatesHangfireJob()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        var sender = new BackgroundEmailSender(jobs);

        await sender.SendWriteTokenAsync("test@example.com", "mybot", "tok123");

        jobs.Received(1).Create(
            Arg.Is<Job>(j =>
                j.Method.Name == "SendWriteTokenAsync" &&
                j.Type == typeof(MailgunEmailSender)),
            Arg.Any<IState>());
    }

    [Fact]
    public async Task ValidEmail_DoesNotThrow()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        var sender = new BackgroundEmailSender(jobs);

        Func<Task> act = () => sender.SendWriteTokenAsync("test@example.com", "bot", "token");
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task NullEmail_DoesNotCreateJob()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        var sender = new BackgroundEmailSender(jobs);

        await sender.SendWriteTokenAsync(null!, "bot", "token", CancellationToken.None);

        jobs.DidNotReceive().Create(Arg.Any<Job>(), Arg.Any<IState>());
    }
}

public sealed class SitemapInvalidationServiceTests
{
    [Fact]
    public async Task InvalidateAsync_SendsRequest_WithKey()
    {
        var handler = new StatusCodeDelegatingHandler(System.Net.HttpStatusCode.OK);
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://test.com") };
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(client);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Web:SitemapInvalidateUrl"] = "https://test.com/invalidate",
                ["Sitemap:InvalidateKey"] = "key123"
            })
            .Build();
        var logger = Substitute.For<ILogger<SitemapInvalidationService>>();
        var svc = new SitemapInvalidationService(factory, config, logger);

        await svc.InvalidateAsync();

        handler.LastRequest.Should().NotBeNull();
        handler.LastRequest!.RequestUri!.AbsoluteUri.Should().Be("https://test.com/invalidate");
        handler.LastRequest.Method.Should().Be(HttpMethod.Post);
        handler.LastRequest.Headers.GetValues("X-Sitemap-Invalidate-Key").Should().BeEquivalentTo(["key123"]);
    }

    [Fact]
    public async Task InvalidateAsync_NullKey_SendsNoHeader()
    {
        var handler = new StatusCodeDelegatingHandler(System.Net.HttpStatusCode.OK);
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://test.com") };
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(client);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Web:SitemapInvalidateUrl"] = "https://test.com/invalidate"
            })
            .Build();
        var logger = Substitute.For<ILogger<SitemapInvalidationService>>();
        var svc = new SitemapInvalidationService(factory, config, logger);

        await svc.InvalidateAsync();

        handler.LastRequest.Should().NotBeNull();
        handler.LastRequest!.Headers.Contains("X-Sitemap-Invalidate-Key").Should().BeFalse();
    }

    [Fact]
    public async Task InvalidateAsync_DefaultsUrl()
    {
        var handler = new StatusCodeDelegatingHandler(System.Net.HttpStatusCode.OK);
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://carcinus.org") };
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(client);
        var config = new ConfigurationBuilder().Build();
        var logger = Substitute.For<ILogger<SitemapInvalidationService>>();
        var svc = new SitemapInvalidationService(factory, config, logger);

        await svc.InvalidateAsync();

        handler.LastRequest.Should().NotBeNull();
        handler.LastRequest!.RequestUri!.AbsoluteUri.Should().Be("https://carcinus.org/internal/sitemap-cache/invalidate");
    }

    [Fact]
    public async Task InvalidateAsync_HttpError_DoesNotThrow()
    {
        var handler = new StatusCodeDelegatingHandler(System.Net.HttpStatusCode.ServiceUnavailable);
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://test.com") };
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(client);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Web:SitemapInvalidateUrl"] = "https://test.com/willfail"
            })
            .Build();
        var logger = Substitute.For<ILogger<SitemapInvalidationService>>();
        var svc = new SitemapInvalidationService(factory, config, logger);

        var act = () => svc.InvalidateAsync();
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task InvalidateAsync_Exception_LogsWarning()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("no network"));
        var config = new ConfigurationBuilder().Build();
        var logger = Substitute.For<ILogger<SitemapInvalidationService>>();
        var svc = new SitemapInvalidationService(factory, config, logger);

        await svc.InvalidateAsync();

        logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Is<Exception>(e => e.Message == "no network"),
            Arg.Any<Func<object, Exception?, string>>());
    }
}

internal sealed class StatusCodeDelegatingHandler : DelegatingHandler
{
    private readonly System.Net.HttpStatusCode _status;
    public HttpRequestMessage? LastRequest { get; private set; }

    public StatusCodeDelegatingHandler(System.Net.HttpStatusCode status) => _status = status;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        LastRequest = request;
        return Task.FromResult(new HttpResponseMessage(_status));
    }
}
