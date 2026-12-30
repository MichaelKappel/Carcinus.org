using Carcinus.Domain.Entities;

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
    bool IsPublished,
    bool IsListed,
    int VersionNumber,
    DateTime DateCreatedUtc,
    DateTime DateModifiedUtc
)
{
    public static PersonaDto Of(Persona p, string botName) => new(
        p.PersonaId, p.BotId, botName, p.Slug, p.DisplayName, p.RoleTitle,
        p.ShortDescription, p.LongDescription, p.AvatarUrl,
        p.GetTagsArray(), p.GetCapabilitiesArray(), p.GetSameAsArray(),
        p.IsPublished, p.IsListed, p.VersionNumber, p.DateCreatedUtc, p.DateModifiedUtc);
}
