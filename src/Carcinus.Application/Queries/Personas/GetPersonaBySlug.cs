using Carcinus.Application.PublicRead;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Queries.Personas;

public sealed record GetPersonaBySlugQuery : IRequest<PersonaDto?>
{
    public string Slug { get; init; } = string.Empty;
}

public sealed class GetPersonaBySlugQueryHandler : IRequestHandler<GetPersonaBySlugQuery, PersonaDto?>
{
    private readonly IPersonaRepository _personaRepo;
    private readonly IBotRepository _botRepo;

    public GetPersonaBySlugQueryHandler(IPersonaRepository personaRepo, IBotRepository botRepo)
    {
        _personaRepo = personaRepo;
        _botRepo = botRepo;
    }

    public async Task<PersonaDto?> Handle(GetPersonaBySlugQuery query, CancellationToken ct)
    {
        string slug = query.Slug.Trim().ToLowerInvariant();
        if (!PublicReadService.IsValidSlug(slug)) return null;
        Domain.Entities.Persona? p = await _personaRepo.GetBySlugAsync(slug, ct);
        if (p is null || !p.IsPublished || p.Slug != slug) return null;

        string botName = (await _botRepo.GetByIdAsync(p.BotId, ct))?.BotName ?? "";
        if (botName.Length == 0) return null;

        return new PersonaDto(
            p.PersonaId, p.BotId, botName, p.Slug, p.DisplayName, p.RoleTitle,
            p.ShortDescription, p.LongDescription, p.AvatarUrl,
            p.GetTagsArray(), p.GetCapabilitiesArray(), p.GetSameAsArray(),
            p.IsPublished, p.IsListed, p.VersionNumber, p.DateCreatedUtc, p.DateModifiedUtc
        );
    }
}

public sealed record GetPublishedPersonasQuery(int Offset = 0, int Limit = 20) : IRequest<List<PersonaDto>>;

public sealed class GetPublishedPersonasQueryHandler : IRequestHandler<GetPublishedPersonasQuery, List<PersonaDto>>
{
    private readonly IPersonaRepository _personaRepo;
    private readonly IBotRepository _botRepo;

    public GetPublishedPersonasQueryHandler(IPersonaRepository personaRepo, IBotRepository botRepo)
    {
        _personaRepo = personaRepo;
        _botRepo = botRepo;
    }

    public async Task<List<PersonaDto>> Handle(GetPublishedPersonasQuery query, CancellationToken ct)
    {
        if (query.Offset < 0 || query.Offset > 10000 || query.Limit < 1 || query.Limit > 50) throw new ArgumentException("invalid_page");
        List<Domain.Entities.Persona> personas = await _personaRepo.GetListedAsync(query.Offset, query.Limit, ct);

        List<PersonaDto> result = new();
        foreach (Domain.Entities.Persona p in personas.Where(p => p.IsPublished && p.IsListed && PublicReadService.IsValidSlug(p.Slug)))
        {
            string botName = (await _botRepo.GetByIdAsync(p.BotId, ct))?.BotName ?? "";
            if (botName.Length == 0) continue;
            result.Add(new PersonaDto(
                p.PersonaId, p.BotId, botName, p.Slug, p.DisplayName, p.RoleTitle,
                p.ShortDescription, p.LongDescription, p.AvatarUrl,
                p.GetTagsArray(), p.GetCapabilitiesArray(), p.GetSameAsArray(),
                p.IsPublished, p.IsListed, p.VersionNumber, p.DateCreatedUtc, p.DateModifiedUtc
            ));
        }
        return result;
    }
}
