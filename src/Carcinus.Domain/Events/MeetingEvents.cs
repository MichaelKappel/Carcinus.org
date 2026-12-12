using MediatR;

namespace Carcinus.Domain.Events;

public sealed record MeetingCreatedEvent(Guid MeetingId, string MeetingCode, string Title, string? CreatedByBotId, DateTime CreatedAtUtc) : INotification;

public sealed record ParticipantJoinedEvent(Guid MeetingId, string MeetingCode, string DisplayName, string ParticipantType, DateTime JoinedAtUtc) : INotification;

public sealed record MeetingClosedEvent(Guid MeetingId, string MeetingCode, string Title, DateTime ClosedAtUtc) : INotification;
