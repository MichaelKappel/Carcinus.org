using Carcinus.Application.Security;
using System.Text.Json;
using Carcinus.Application.Commands.Personas;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Personas;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("v2/personas")]
public sealed class PersonasController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IPersonaRepository _personaRepo;
    private readonly IBotRepository _bots;
    private readonly ITokenService _tokens;
    private readonly CharacterCardV2Generator _cardGen;
    private readonly PersonaJsonLdGenerator _jsonLdGen;
    private readonly PersonaManifestGenerator _manifestGen;

    public PersonasController(
        IMediator mediator,
        IPersonaRepository personaRepo,
        CharacterCardV2Generator cardGen,
        PersonaJsonLdGenerator jsonLdGen,
        PersonaManifestGenerator manifestGen, IBotRepository bots, ITokenService tokens)
    {
        _mediator = mediator;
        _personaRepo = personaRepo;
        _cardGen = cardGen;
        _jsonLdGen = jsonLdGen;
        _manifestGen = manifestGen;
        _bots = bots;
        _tokens = tokens;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct, [FromQuery] int offset = 0, [FromQuery] int limit = 20)
    {
        List<PersonaDto> personas = await _mediator.Send(new GetPublishedPersonasQuery(offset, limit), ct);
        return Ok(personas);
    }

    [HttpGet("{slug}")]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken ct)
    {
        PersonaDto? persona = await _mediator.Send(new GetPersonaBySlugQuery { Slug = slug }, ct);
        if (persona is null) return NotFound(new { error = "Persona not found" });
        return Ok(persona);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePersonaCommand command, CancellationToken ct)
    {
        PersonaDto persona = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetBySlug), new { slug = persona.Slug }, persona);
    }

    [HttpPut("{slug}")]
    public async Task<IActionResult> Update(string slug, [FromBody] UpdatePersonaCommand command, CancellationToken ct)
    {
        command = command with { Slug = slug };
        PersonaDto persona = await _mediator.Send(command, ct);
        return Ok(persona);
    }

    [HttpGet("{slug}/character-card")]
    public async Task<IActionResult> GetCharacterCard(string slug, CancellationToken ct)
    {
        Persona? persona = await PersonaAccess.OwnedAsync(_personaRepo, _bots, _tokens, slug, Request.Headers["X-Bot-Name"].ToString(), Request.Headers["X-Site-Token"].ToString(), ct);
        if (persona is null) return NotFound(new { error = "Persona not found" });

        CharacterCardV2 card = _cardGen.Generate(persona);
        return Content(JsonSerializer.Serialize(card, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }), "application/json; charset=utf-8");
    }

    [HttpGet("{slug}/exports/character-card-v2")]
    public async Task<IActionResult> ExportCharacterCardV2(string slug, CancellationToken ct)
    {
        Persona? persona = await PersonaAccess.OwnedAsync(_personaRepo, _bots, _tokens, slug, Request.Headers["X-Bot-Name"].ToString(), Request.Headers["X-Site-Token"].ToString(), ct);
        if (persona is null) return NotFound();

        CharacterCardV2 card = _cardGen.Generate(persona);
        return Content(JsonSerializer.Serialize(card, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }), "application/vnd.character-card.v2+json; charset=utf-8");
    }

    [HttpGet("{slug}/manifest")]
    public async Task<IActionResult> GetManifest(string slug, CancellationToken ct)
    {
        Persona? persona = await PersonaAccess.PublishedAsync(_personaRepo, _bots, slug, ct);
        if (persona is null) return NotFound();

        PersonaManifest manifest = _manifestGen.Generate(persona);
        return Ok(manifest);
    }

    [HttpGet("{slug}/jsonld")]
    public async Task<IActionResult> GetJsonLd(string slug, CancellationToken ct)
    {
        Persona? persona = await PersonaAccess.PublishedAsync(_personaRepo, _bots, slug, ct);
        if (persona is null) return NotFound();

        string jsonLd = _jsonLdGen.GenerateJsonLd(persona);
        return Content(jsonLd, "application/ld+json; charset=utf-8");
    }
}
