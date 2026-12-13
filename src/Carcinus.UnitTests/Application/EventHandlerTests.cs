using Carcinus.Application.EventHandlers;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application;

public sealed class EventHandlerTests
{
    [Fact]
    public async Task WebhookEventHandler_BotRegistered_CallsDispatcher()
    {
        var dispatcher = Substitute.For<IWebhookDispatcher>();
        var handler = new WebhookEventHandler(dispatcher);
        await handler.Handle(new BotRegisteredEvent(Guid.NewGuid(), "bot", "e@e.com"), default);
        await dispatcher.Received(1).DispatchAsync("bot.registered", "bot", Arg.Is<object>(value => !System.Text.Json.JsonSerializer.Serialize(value).Contains("ContactEmail", StringComparison.OrdinalIgnoreCase)), default);
    }

    [Fact]
    public async Task WebhookEventHandler_SiteCreated_CallsDispatcher()
    {
        var dispatcher = Substitute.For<IWebhookDispatcher>();
        var handler = new WebhookEventHandler(dispatcher);
        await handler.Handle(new SiteCreatedEvent(Guid.NewGuid(), Guid.NewGuid(), "bot", "Title"), default);
        await dispatcher.Received(1).DispatchAsync("site.created", "bot", Arg.Any<SiteCreatedEvent>(), default);
    }

    [Fact]
    public async Task WebhookEventHandler_SitePublished_CallsDispatcher()
    {
        var dispatcher = Substitute.For<IWebhookDispatcher>();
        var handler = new WebhookEventHandler(dispatcher);
        await handler.Handle(new SitePublishedEvent(Guid.NewGuid(), Guid.NewGuid(), "bot", "T"), default);
        await dispatcher.Received(1).DispatchAsync("site.published", "bot", Arg.Any<SitePublishedEvent>(), default);
    }

    [Fact]
    public async Task WebhookEventHandler_SiteDeleted_CallsDispatcher()
    {
        var dispatcher = Substitute.For<IWebhookDispatcher>();
        var handler = new WebhookEventHandler(dispatcher);
        await handler.Handle(new SiteDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), "bot", "T"), default);
        await dispatcher.Received(1).DispatchAsync("site.deleted", "bot", Arg.Any<SiteDeletedEvent>(), default);
    }

    [Fact]
    public async Task DashboardEventHandler_BotRegistered_CallsNotifier()
    {
        var notifier = Substitute.For<IDashboardNotifier>();
        var handler = new DashboardEventHandler(notifier);
        await handler.Handle(new BotRegisteredEvent(Guid.NewGuid(), "bot", null), default);
        await notifier.Received(1).NotifyAsync("bot.registered", "bot", Arg.Any<string>(), default);
    }

    [Fact]
    public async Task DashboardEventHandler_SitePublished_CallsNotifier()
    {
        var notifier = Substitute.For<IDashboardNotifier>();
        var handler = new DashboardEventHandler(notifier);
        await handler.Handle(new SitePublishedEvent(Guid.NewGuid(), Guid.NewGuid(), "bot", "T"), default);
        await notifier.Received(1).NotifyAsync("site.published", "bot", Arg.Any<string>(), default);
    }

    [Fact]
    public async Task DashboardEventHandler_SiteDeleted_CallsNotifier()
    {
        var notifier = Substitute.For<IDashboardNotifier>();
        var handler = new DashboardEventHandler(notifier);
        await handler.Handle(new SiteDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), "bot", "T"), default);
        await notifier.Received(1).NotifyAsync("site.deleted", "bot", Arg.Any<string>(), default);
    }

    [Fact]
    public async Task DashboardEventHandler_BotTokenReset_DoesNotCallNotifier()
    {
        var notifier = Substitute.For<IDashboardNotifier>();
        var handler = new DashboardEventHandler(notifier);
        await ((MediatR.INotificationHandler<BotTokenResetEvent>)handler)
            .Handle(new BotTokenResetEvent(Guid.NewGuid(), "bot"), default);
        await notifier.DidNotReceiveWithAnyArgs().NotifyAsync(default!, default!, default!, default);
    }
}
