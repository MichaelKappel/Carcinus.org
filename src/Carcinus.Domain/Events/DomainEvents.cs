using MediatR;

namespace Carcinus.Domain.Events;

public sealed record BotRegisteredEvent(Guid BotId, string BotName, string? ContactEmail) : INotification;

public sealed record BotTokenResetEvent(Guid BotId, string BotName) : INotification;

public sealed record SiteCreatedEvent(Guid SiteId, Guid BotId, string BotName, string Title) : INotification;

public sealed record SiteUpdatedEvent(Guid SiteId, Guid BotId, string BotName, string Title) : INotification;

public sealed record SitePublishedEvent(Guid SiteId, Guid BotId, string BotName, string Title) : INotification;

public sealed record SiteDeletedEvent(Guid SiteId, Guid BotId, string BotName, string Title) : INotification;
