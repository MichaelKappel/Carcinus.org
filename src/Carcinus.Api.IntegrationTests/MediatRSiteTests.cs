using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Queries.Sites;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Security;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Carcinus.Api.IntegrationTests;

public sealed class MediatRSiteTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IMediator _mediator;

    public MediatRSiteTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SiteFactoryDbContext>(o =>
            o.UseInMemoryDatabase($"SiteTest_{Guid.NewGuid()}"));
        services.AddScoped<Carcinus.Domain.Interfaces.IBotRepository, Carcinus.Infrastructure.Persistence.EfBotRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.ISiteRepository, Carcinus.Infrastructure.Persistence.EfSiteRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.ITokenService, TokenService>();
        services.AddScoped<Carcinus.Domain.Interfaces.IAuditLogger, Carcinus.Infrastructure.Persistence.EfAuditLogger>();
        services.AddScoped<Carcinus.Domain.Interfaces.ISitePublisher, Carcinus.Infrastructure.Publishing.FileSystemSitePublisher>();
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IEmailSender>());
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IWebhookDispatcher>());
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Application.DependencyInjection).Assembly));
        services.Configure<Carcinus.Infrastructure.Publishing.PublishOptions>(o =>
            o.OutputRoot = Path.Combine(Path.GetTempPath(), $"pub-{Guid.NewGuid()}"));

        _provider = services.BuildServiceProvider();
        _mediator = _provider.GetRequiredService<IMediator>();

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        db.Database.EnsureCreated();
    }

    private async Task<(string, string)> Register(string name)
    {
        var r = await _mediator.Send(new RegisterBotCommand
        {
            BotName = name, ContactEmail = $"{name}@t.com"
        });
        return (name, r.WriteToken);
    }

    [Fact]
    public async Task DetachedSiteUpdateCannotReplaceTrackedOwnerOrUseAnotherBotId()
    {
        var (name, token) = await Register("detached-owner");
        var created = await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "Original", HtmlTemplate = "<html></html>", WriteToken = token
        });
        var sites = _provider.GetRequiredService<Carcinus.Domain.Interfaces.ISiteRepository>();
        var snapshot = (await sites.GetByIdAsync(created.SiteId))!;
        snapshot.Bot!.WriteTokenHash = "stale";
        snapshot.Title = "Updated";
        await sites.UpdateAsync(snapshot);
        var saved = (await sites.GetByIdAsync(created.SiteId))!;
        Assert.Equal("Updated", saved.Title);
        Assert.NotEqual("stale", saved.Bot!.WriteTokenHash);

        snapshot.BotId = Guid.NewGuid();
        snapshot.Title = "Rejected";
        await Assert.ThrowsAsync<KeyNotFoundException>(() => sites.UpdateAsync(snapshot));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => sites.DeleteAsync(snapshot));
        Assert.Equal("Updated", (await sites.GetByIdAsync(created.SiteId))!.Title);
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsSite()
    {
        var (name, token) = await Register("creator");
        var result = await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "My Site", HtmlTemplate = "<html></html>", WriteToken = token
        });

        result.Title.Should().Be("My Site");
        result.IsPublished.Should().BeFalse();
        result.Version.Should().Be(1);
    }

    [Fact]
    public async Task Create_InvalidToken_Throws()
    {
        var (name, _) = await Register("notoken");
        var act = () => _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "X", HtmlTemplate = "<html></html>", WriteToken = "bad"
        });
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Update_ValidRequest_UpdatesAndIncrementsVersion()
    {
        var (name, token) = await Register("updater");
        var created = await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "Old", HtmlTemplate = "<html></html>", WriteToken = token
        });

        var result = await _mediator.Send(new UpdateSiteCommand
        {
            SiteId = created.SiteId, BotName = name, WriteToken = token, Title = "New Title"
        });

        result.Title.Should().Be("New Title");
        result.Version.Should().Be(2);
    }

    [Fact]
    public async Task Delete_RemovesSite()
    {
        var (name, token) = await Register("deleter");
        var created = await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "Del", HtmlTemplate = "<html></html>", WriteToken = token
        });

        await _mediator.Send(new DeleteSiteCommand
        {
            SiteId = created.SiteId, BotName = name, WriteToken = token
        });

        var act = () => _mediator.Send(new GetSiteByIdQuery { SiteId = created.SiteId });
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task ListAll_ReturnsSites()
    {
        var (name, token) = await Register("lister");
        await _mediator.Send(new CreateSiteCommand
        {
            BotName = name, Title = "A", HtmlTemplate = "<html></html>", WriteToken = token
        });

        var result = await _mediator.Send(new GetAllSitesQuery());
        result.Should().NotBeEmpty();
    }

    public void Dispose()
    {
        _provider.Dispose();
    }
}
