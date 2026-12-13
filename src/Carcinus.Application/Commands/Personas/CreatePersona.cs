using Carcinus.Application.PublicRead;
using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Commands.Personas;

public sealed record CreatePersonaCommand : IRequest<PersonaDto>
{
    public string BotName { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string? RoleTitle { get; init; }
    public string? ShortDescription { get; init; }
    public string? LongDescription { get; init; }
    public string? AvatarUrl { get; init; }
    public string[]? Tags { get; init; }
    public string[]? Capabilities { get; init; }
    public string[]? SameAsLinks { get; init; }
    public string? VoiceStyle { get; init; }
    public string? SystemPrompt { get; init; }
    public string? PostHistoryInstructions { get; init; }
    public string? Greeting { get; init; }
    public string? ExampleDialogues { get; init; }
    public string? PublicProfileHtml { get; init; }
    public string WriteToken { get; init; } = string.Empty;
}

public sealed class CreatePersonaCommandHandler : IRequestHandler<CreatePersonaCommand, PersonaDto>
{
    private readonly IPersonaRepository _personaRepo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;

    public CreatePersonaCommandHandler(IPersonaRepository personaRepo, IBotRepository botRepo, ITokenService tokenService)
    {
        _personaRepo = personaRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
    }

    public async Task<PersonaDto> Handle(CreatePersonaCommand command, CancellationToken ct)
    {
        string slug = command.Slug?.Trim().ToLowerInvariant() ?? "";
        if (!PublicReadService.IsValidSlug(slug)) throw new ArgumentException("Invalid persona slug.");
        PersonaInput.Validate(command.DisplayName, command.RoleTitle, command.ShortDescription, command.AvatarUrl,
            command.LongDescription, command.SystemPrompt, command.PostHistoryInstructions, command.Greeting,
            command.ExampleDialogues, command.PublicProfileHtml, command.Tags, command.Capabilities, command.SameAsLinks);
        Bot bot = await _botRepo.GetByBotNameAsync(command.BotName, ct)
            ?? throw new KeyNotFoundException(ErrorCodes.BotNotFound);

        if (!BotOwnerAccess.Matches(bot, command.WriteToken, _tokenService))
            throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);

        if (await _personaRepo.ExistsBySlugAsync(slug, ct))
            throw new InvalidOperationException("PERSONA_SLUG_EXISTS");

        Persona persona = new()
        {
            PersonaId = Guid.NewGuid(),
            BotId = bot.BotId,
            Slug = slug,
            DisplayName = command.DisplayName,
            RoleTitle = command.RoleTitle,
            ShortDescription = command.ShortDescription,
            LongDescription = command.LongDescription,
            AvatarUrl = command.AvatarUrl,
            VoiceStyle = command.VoiceStyle,
            SystemPrompt = command.SystemPrompt,
            PostHistoryInstructions = command.PostHistoryInstructions,
            Greeting = command.Greeting,
            ExampleDialogues = command.ExampleDialogues,
            PublicProfileHtml = command.PublicProfileHtml,
            IsPublished = true,
            IsListed = true,
            DateCreatedUtc = DateTime.UtcNow,
            DateModifiedUtc = DateTime.UtcNow
        };

        if (command.Tags is not null) persona.SetTags(command.Tags);
        if (command.Capabilities is not null) persona.SetCapabilities(command.Capabilities);
        if (command.SameAsLinks is not null) persona.SetSameAs(command.SameAsLinks);

        await _personaRepo.AddAsync(persona, ct);
        return MapToDto(persona, command.BotName);
    }

    internal static PersonaDto MapToDto(Persona p, string botName) => new(
        p.PersonaId, p.BotId, botName, p.Slug, p.DisplayName, p.RoleTitle,
        p.ShortDescription, p.LongDescription, p.AvatarUrl,
        p.GetTagsArray(), p.GetCapabilitiesArray(), p.GetSameAsArray(),
        p.IsPublished, p.IsListed, p.VersionNumber, p.DateCreatedUtc, p.DateModifiedUtc
    );
}
