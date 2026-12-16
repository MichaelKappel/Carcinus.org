using Carcinus.Application.PublicRead;
using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Queries.Sites;
using Carcinus.Application.Queries.Content;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Publishing;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Carcinus.Api.IntegrationTests.Routing;

public sealed class ApiRoutingIntegrationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IMediator _mediator;

    public ApiRoutingIntegrationTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IPublicSiteReadRepository, Carcinus.Infrastructure.PublicRead.EfPublicSiteReadRepository>();
        services.AddSingleton(Substitute.For<IPublicTemplateIndex>());
        services.AddSingleton(PublicReadService.ParseOrigin(null));
        services.AddScoped<PublicReadService>();
        services.AddDbContext<SiteFactoryDbContext>(o =>
            o.UseInMemoryDatabase($"RoutingTest_{Guid.NewGuid()}"));

        services.AddScoped<Carcinus.Domain.Interfaces.IBotRepository, Carcinus.Infrastructure.Persistence.EfBotRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.ISiteRepository, Carcinus.Infrastructure.Persistence.EfSiteRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.ITokenService, TokenService>();
        services.AddScoped<Carcinus.Domain.Interfaces.IAuditLogger, Carcinus.Infrastructure.Persistence.EfAuditLogger>();
        services.AddScoped<Carcinus.Domain.Interfaces.ISitePublisher, FileSystemSitePublisher>();
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IEmailSender>());
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IWebhookDispatcher>());
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IDashboardNotifier>());
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(
            typeof(Carcinus.Application.DependencyInjection).Assembly));
        services.Configure<PublishOptions>(o =>
            o.OutputRoot = Path.Combine(Path.GetTempPath(), $"pub-{Guid.NewGuid()}"));

        _provider = services.BuildServiceProvider();
        _mediator = _provider.GetRequiredService<IMediator>();

        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>().Database.EnsureCreated();
    }

    private async Task<(string, string)> RegisterBot(string name)
    {
        var r = await _mediator.Send(new RegisterBotCommand { BotName = name, ContactEmail = $"{name}@test.com" });
        return (name, r.WriteToken);
    }

    [Fact]
    public async Task GetPublishedSites_AfterPublish_ContainsSite()
    {
        var (name, token) = await RegisterBot("router");
        var site = await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "Route Test Site",
            HtmlTemplate = "<html><body>{{Content}}</body></html>",
            WriteToken = token
        });
        await _mediator.Send(new PublishSiteCommand
        {
            SiteId = site.SiteId, BotName = name, WriteToken = token
        });

        var published = await _mediator.Send(new GetPublishedSitesQuery());
        published.Should().ContainSingle(s => s.Title == "Route Test Site");
        published[0].IsPublished.Should().BeTrue();
    }

    [Fact]
    public async Task GetPublishedSites_Unpublished_NotReturned()
    {
        var (name, token) = await RegisterBot("unpub");
        await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "Unpublished", HtmlTemplate = "<html></html>", WriteToken = token
        });

        var published = await _mediator.Send(new GetPublishedSitesQuery());
        published.Should().NotContain(s => s.Title == "Unpublished");
    }

    [Fact]
    public async Task GetAllSites_IncludesUnpublished()
    {
        var (name, token) = await RegisterBot("all-sites");
        await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "AllTest", HtmlTemplate = "<html></html>", WriteToken = token
        });

        var all = await _mediator.Send(new GetAllSitesQuery());
        all.Should().Contain(s => s.Title == "AllTest");
    }

    [Fact]
    public async Task GetSiteByBotName_AfterCreate_ReturnsSite()
    {
        var (name, token) = await RegisterBot("by-name");
        var created = await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "ByName", HtmlTemplate = "<html></html>", WriteToken = token
        });

        var found = await _mediator.Send(new GetSiteByBotNameQuery { BotName = name });
        found.SiteId.Should().Be(created.SiteId);
        found.Title.Should().Be("ByName");
    }

    [Fact]
    public async Task PublishSite_SetsIsPublished()
    {
        var (name, token) = await RegisterBot("pub-flag");
        var site = await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "PFlag", HtmlTemplate = "<html></html>", WriteToken = token
        });

        var published = await _mediator.Send(new PublishSiteCommand
        {
            SiteId = site.SiteId, BotName = name, WriteToken = token
        });

        published.Should().NotBeNullOrWhiteSpace();
        var p = await _mediator.Send(new GetPublishedSitesQuery());
        p.Should().ContainSingle(s => s.Title == "PFlag");
    }

    [Fact]
    public async Task SecondCurrentSite_SingleBot_IsRejected()
    {
        var (name, token) = await RegisterBot("multi");
        await _mediator.Send(new CreateSiteCommand { BotName = name, Title = "SiteA", HtmlTemplate = "<html></html>", WriteToken = token });
        var second = () => _mediator.Send(new CreateSiteCommand { BotName = name, Title = "SiteB", HtmlTemplate = "<html></html>", WriteToken = token });
        await second.Should().ThrowAsync<InvalidOperationException>().WithMessage("current_site_exists");
        var all = await _mediator.Send(new GetAllSitesQuery());
        all.Should().ContainSingle(s => s.Title == "SiteA");
        all.Should().NotContain(s => s.Title == "SiteB");
    }

    [Fact]
    public async Task GetLlmstxtFull_WithPublishedSites_ReturnsMarkdown()
    {
        var (name, token) = await RegisterBot("llm-site");
        var site = await _mediator.Send(new CreateSiteCommand { BotName = name, Title = "LLM", Description = "Desc", HtmlTemplate = "<html></html>", WriteToken = token });
        await _mediator.Send(new PublishSiteCommand { SiteId = site.SiteId, BotName = name, WriteToken = token });

        var result = await _mediator.Send(new GetLlmstxtFullQuery());

        result.ContentType.Should().Be("text/markdown");
        result.Content.Should().Contain("LLM");
    }

    public void Dispose() => _provider.Dispose();
}
