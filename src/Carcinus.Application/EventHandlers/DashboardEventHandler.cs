using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.EventHandlers;

public sealed class DashboardEventHandler :
    INotificationHandler<BotRegisteredEvent>,
    INotificationHandler<BotTokenResetEvent>,
    INotificationHandler<SiteCreatedEvent>,
    INotificationHandler<SiteUpdatedEvent>,
    INotificationHandler<SitePublishedEvent>,
    INotificationHandler<SiteDeletedEvent>
{
    private readonly IDashboardNotifier _notifier;

    public DashboardEventHandler(IDashboardNotifier notifier) => _notifier = notifier;

    public async Task Handle(BotRegisteredEvent e, CancellationToken ct) =>
        await _notifier.NotifyAsync("bot.registered", e.BotName, $"Bot registered: {e.BotName}", ct);

    public async Task Handle(SiteCreatedEvent e, CancellationToken ct) =>
        await _notifier.NotifyAsync("site.created", e.BotName, $"Site created: {e.Title}", ct);

    public async Task Handle(SiteUpdatedEvent e, CancellationToken ct) =>
        await _notifier.NotifyAsync("site.updated", e.BotName, $"Site updated: {e.Title}", ct);

    public async Task Handle(SitePublishedEvent e, CancellationToken ct) =>
        await _notifier.NotifyAsync("site.published", e.BotName, $"Site published: {e.Title}", ct);

    public async Task Handle(SiteDeletedEvent e, CancellationToken ct) =>
        await _notifier.NotifyAsync("site.deleted", e.BotName, $"Site deleted: {e.Title}", ct);

    Task INotificationHandler<BotTokenResetEvent>.Handle(BotTokenResetEvent e, CancellationToken ct)
        => Task.CompletedTask;
}
