using Carcinus.Application.DTOs;
using Carcinus.Application.Security;
using Carcinus.Domain;
using Carcinus.Domain.Interfaces;
using Carcinus.Application.Messaging;
using Carcinus.Domain.Entities;

namespace Carcinus.Application.Queries.Personas;

public sealed record GetPersonaBySlugQuery : IQuery<PersonaDto?>
{
    public string Slug { get; init; } = string.Empty;
}

public sealed class GetPersonaBySlugQueryHandler(IPersonaRepository personas, IBotRepository bots) : IRequestHandler<GetPersonaBySlugQuery, PersonaDto?>
{
    public async Task<PersonaDto?> Handle(GetPersonaBySlugQuery query, CancellationToken ct) =>
        await PersonaAccess.PublishedAsync(personas, bots, query.Slug, ct) is { } persona && await bots.GetByIdAsync(persona.BotId, ct) is { } bot ? PersonaDto.Of(persona, bot.BotName) : null;
}

public sealed record GetPublishedPersonasQuery(int Offset = 0, int Limit = 20) : IQuery<List<PersonaDto>>;

public sealed class GetPublishedPersonasQueryHandler(IPersonaRepository personas, IBotRepository bots) : IRequestHandler<GetPublishedPersonasQuery, List<PersonaDto>>
{
    public async Task<List<PersonaDto>> Handle(GetPublishedPersonasQuery query, CancellationToken ct)
    {
        if (query.Offset < 0 || query.Offset > 10000 || query.Limit < 1 || query.Limit > 50) throw new InvalidInputException("invalid_page");
        Persona[] listed = (await personas.GetListedAsync(query.Offset, query.Limit, ct)).Where(p => p.IsPublished && p.IsListed && Slug.IsValid(p.Slug)).ToArray();
        Dictionary<Guid, string> names = await bots.GetNamesAsync([.. listed.Select(p => p.BotId).Distinct()], ct);
        return [.. listed.Where(p => names.ContainsKey(p.BotId)).Select(p => PersonaDto.Of(p, names[p.BotId]))];
    }
}
