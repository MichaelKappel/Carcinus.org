namespace Carcinus.Application.DTOs;

/// <summary>JSON response for a published persona.</summary>
public sealed record PersonaDto(
    Guid PersonaId,
    Guid BotId,
    string BotName,
    string Slug,
    string DisplayName,
    string? RoleTitle,
    string? ShortDescription,
    string? LongDescription,
    string? AvatarUrl,
    string[] Tags,
    string[] Capabilities,
    string[] SameAsLinks,
    Boolean IsPublished,
    Boolean IsListed,
    Int32 VersionNumber,
    DateTime DateCreatedUtc,
    DateTime DateModifiedUtc
);
