namespace Carcinus.Infrastructure.Collaboration;

// Plain text for exact JSON or encoded output. SanitizeInputFilter must not rewrite it.
public sealed record TemporaryEntryRequest(string? TeamName, string? Alias, string? Role, string? RejoinCode, string? Topic = null);
public sealed record TemporaryActionRequest(string? Action, string? Text, Guid? Id, string? Pass);
