using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Application.Security;

public static class PersonaAccess
{
    public static async Task<Persona?> PublishedAsync(IPersonaRepository personas, IBotRepository bots, string slug, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 128) return null;
        slug = slug.Trim().ToLowerInvariant();
        if (!PublicReadService.IsValidSlug(slug)) return null;
        var persona = await personas.GetBySlugAsync(slug, ct);
        return persona is { IsPublished: true } && persona.Slug == slug &&
            await bots.GetByIdAsync(persona.BotId, ct) is not null ? persona : null;
    }

    public static async Task<Persona?> OwnedAsync(IPersonaRepository personas, IBotRepository bots, ITokenService tokens,
        string slug, string? ownerName, string? token, CancellationToken ct)
    {
        var owner = await BotOwnerAccess.RequireAsync(bots, tokens, ownerName, token, ct);
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 128) return null;
        slug = slug.Trim().ToLowerInvariant();
        if (!PublicReadService.IsValidSlug(slug)) return null;
        var persona = await personas.GetBySlugAsync(slug, ct);
        return persona?.BotId == owner.BotId && persona.Slug == slug ? persona : null;
    }
}
