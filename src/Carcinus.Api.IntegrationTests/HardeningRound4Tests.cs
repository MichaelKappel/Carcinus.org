using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Queries.Bots;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Security;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Carcinus.Api.IntegrationTests.Hardening;

public sealed class R4_IntegrationHardening : IDisposable
{
    private readonly ServiceProvider _p;
    public R4_IntegrationHardening() { var s = new ServiceCollection(); s.AddLogging(); s.AddDbContext<SiteFactoryDbContext>(o => o.UseInMemoryDatabase($"R4_{Guid.NewGuid()}")); s.AddScoped<Carcinus.Domain.Interfaces.IBotRepository, Carcinus.Infrastructure.Persistence.EfBotRepository>(); s.AddScoped<Carcinus.Domain.Interfaces.ITokenService, TokenService>(); s.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IEmailSender>()); s.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IWebhookDispatcher>()); s.AddSingleton(Substitute.For<Carcinus.Domain.Interfaces.IDashboardNotifier>()); s.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Application.DependencyInjection).Assembly)); _p = s.BuildServiceProvider(); _p.GetRequiredService<SiteFactoryDbContext>().Database.EnsureCreated(); }

    [Fact] public async Task Register_ThenGet_Works() { var m = _p.GetRequiredService<IMediator>(); var r = await m.Send(new RegisterBotCommand { BotName = "r4bot" }, default); var g = await m.Send(new GetBotByBotNameQuery { BotName = "r4bot" }, default); g.BotName.Should().Be("r4bot"); }

    [Fact] public async Task Register_DuplicateFails() { var m = _p.GetRequiredService<IMediator>(); await m.Send(new RegisterBotCommand { BotName = "r4dup" }, default); var a = () => m.Send(new RegisterBotCommand { BotName = "r4dup" }, default); await a.Should().ThrowAsync<InvalidOperationException>(); }

    [Fact] public async Task CheckAvailability_AfterRegister_Unavailable() { var m = _p.GetRequiredService<IMediator>(); await m.Send(new RegisterBotCommand { BotName = "r4avail" }, default); var r = await m.Send(new CheckBotAvailabilityQuery { BotName = "r4avail" }, default); r.Available.Should().BeFalse(); }

    public void Dispose() { _p.Dispose(); }
}