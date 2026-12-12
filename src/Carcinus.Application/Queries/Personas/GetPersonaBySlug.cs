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
        Domain.Entities.Persona? p = await _personaRepo.GetBySlugAsync(query.Slug, ct);
        if (p is null) return null;

        string botName = (await _botRepo.GetByIdAsync(p.BotId, ct))?.BotName ?? "";

        return new PersonaDto(
            p.PersonaId, p.BotId, botName, p.Slug, p.DisplayName, p.RoleTitle,
            p.ShortDescription, p.LongDescription, p.AvatarUrl,
            p.GetTagsArray(), p.GetCapabilitiesArray(), p.GetSameAsArray(),
            p.IsPublished, p.IsListed, p.VersionNumber, p.DateCreatedUtc, p.DateModifiedUtc
        );
    }
}

public sealed record GetPublishedPersonasQuery : IRequest<List<PersonaDto>>;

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
        List<Domain.Entities.Persona> personas = await _personaRepo.GetPublishedAsync(ct);

        List<PersonaDto> result = new();
        foreach (Domain.Entities.Persona p in personas)
        {
            string botName = (await _botRepo.GetByIdAsync(p.BotId, ct))?.BotName ?? "";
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
