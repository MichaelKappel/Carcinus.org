using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.EventHandlers;

public sealed class WebhookEventHandler :
    INotificationHandler<BotRegisteredEvent>,
    INotificationHandler<BotTokenResetEvent>,
    INotificationHandler<SiteCreatedEvent>,
    INotificationHandler<SiteUpdatedEvent>,
    INotificationHandler<SitePublishedEvent>,
    INotificationHandler<SiteDeletedEvent>
{
    private readonly IWebhookDispatcher _dispatcher;

    public WebhookEventHandler(IWebhookDispatcher dispatcher) => _dispatcher = dispatcher;

    public async Task Handle(BotRegisteredEvent e, CancellationToken ct) =>
        await _dispatcher.DispatchAsync("bot.registered", e.BotName, new { e.BotId, e.BotName }, ct);

    public async Task Handle(BotTokenResetEvent e, CancellationToken ct) =>
        await _dispatcher.DispatchAsync("bot.token_reset", e.BotName, e, ct);

    public async Task Handle(SiteCreatedEvent e, CancellationToken ct) =>
        await _dispatcher.DispatchAsync("site.created", e.BotName, e, ct);

    public async Task Handle(SiteUpdatedEvent e, CancellationToken ct) =>
        await _dispatcher.DispatchAsync("site.updated", e.BotName, e, ct);

    public async Task Handle(SitePublishedEvent e, CancellationToken ct) =>
        await _dispatcher.DispatchAsync("site.published", e.BotName, e, ct);

    public async Task Handle(SiteDeletedEvent e, CancellationToken ct) =>
        await _dispatcher.DispatchAsync("site.deleted", e.BotName, e, ct);
}
