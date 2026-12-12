using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Queries.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Security;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Carcinus.Api.IntegrationTests;

public sealed class MediatRBotTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly SiteFactoryDbContext _db;

    public MediatRBotTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SiteFactoryDbContext>(o =>
            o.UseInMemoryDatabase($"BotTest_{Guid.NewGuid()}"));
        services.AddScoped<Carcinus.Domain.Interfaces.IBotRepository, Carcinus.Infrastructure.Persistence.EfBotRepository>();
        services.AddScoped<Carcinus.Domain.Interfaces.ITokenService, TokenService>();
        services.AddScoped<Carcinus.Domain.Interfaces.IAuditLogger, Carcinus.Infrastructure.Persistence.EfAuditLogger>();
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IEmailSender>());
        services.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IWebhookDispatcher>());
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Application.DependencyInjection).Assembly));

        _provider = services.BuildServiceProvider();
        _db = _provider.GetRequiredService<SiteFactoryDbContext>();
        _db.Database.EnsureCreated();
    }

    [Fact]
    public async Task Register_ValidRequest_PersistsBot()
    {
        var mediator = _provider.GetRequiredService<IMediator>();
        var result = await mediator.Send(new RegisterBotCommand
        {
            BotName = "test-bot", ContactEmail = "b@b.com"
        });

        result.BotName.Should().Be("test-bot");
        result.WriteToken.Should().NotBeNullOrWhiteSpace();

        var bot = await _db.Bots.FirstOrDefaultAsync(b => b.BotName == "test-bot");
        bot.Should().NotBeNull();
        bot!.ContactEmail.Should().Be("b@b.com");
    }

    [Fact]
    public async Task Register_Duplicate_Throws()
    {
        var mediator = _provider.GetRequiredService<IMediator>();
        await mediator.Send(new RegisterBotCommand { BotName = "dup" });

        var act = () => mediator.Send(new RegisterBotCommand { BotName = "dup" });
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GetBot_Exists_ReturnsBot()
    {
        var mediator = _provider.GetRequiredService<IMediator>();
        await mediator.Send(new RegisterBotCommand { BotName = "findme" });

        var result = await mediator.Send(new GetBotByBotNameQuery { BotName = "findme" });
        result.BotName.Should().Be("findme");
    }

    [Fact]
    public async Task GetBot_NotFound_Throws()
    {
        var mediator = _provider.GetRequiredService<IMediator>();
        var act = () => mediator.Send(new GetBotByBotNameQuery { BotName = "ghost" });
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task CheckAvailability_Free_ReturnsTrue()
    {
        var mediator = _provider.GetRequiredService<IMediator>();
        var result = await mediator.Send(new CheckBotAvailabilityQuery { BotName = "available" });
        result.Available.Should().BeTrue();
    }

    [Fact]
    public async Task CheckAvailability_Taken_ReturnsFalse()
    {
        var mediator = _provider.GetRequiredService<IMediator>();
        await mediator.Send(new RegisterBotCommand { BotName = "taken" });

        var result = await mediator.Send(new CheckBotAvailabilityQuery { BotName = "taken" });
        result.Available.Should().BeFalse();
    }

    public void Dispose()
    {
        _db.Dispose();
        _provider.Dispose();
    }
}
