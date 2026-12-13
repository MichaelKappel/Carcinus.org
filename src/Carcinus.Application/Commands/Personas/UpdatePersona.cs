using Carcinus.Application.PublicRead;
using Carcinus.Application.Security;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using MediatR;

namespace Carcinus.Application.Commands.Personas;

public sealed record UpdatePersonaCommand : IRequest<PersonaDto>
{
    public string Slug { get; init; } = string.Empty;
    public string BotName { get; init; } = string.Empty;
    public string WriteToken { get; init; } = string.Empty;
    public string? DisplayName { get; init; }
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
    public Boolean? IsPublished { get; init; }
    public Boolean? IsListed { get; init; }
}

public sealed class UpdatePersonaCommandHandler : IRequestHandler<UpdatePersonaCommand, PersonaDto>
{
    private readonly IPersonaRepository _personaRepo;
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;

    public UpdatePersonaCommandHandler(IPersonaRepository personaRepo, IBotRepository botRepo, ITokenService tokenService)
    {
        _personaRepo = personaRepo;
        _botRepo = botRepo;
        _tokenService = tokenService;
    }

    public async Task<PersonaDto> Handle(UpdatePersonaCommand command, CancellationToken ct)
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

        Persona persona = await _personaRepo.GetBySlugAsync(slug, ct)
            ?? throw new KeyNotFoundException("PERSONA_NOT_FOUND");

        BotOwnerAccess.RequireResource(persona.BotId, bot, "PERSONA_NOT_FOUND");

        if (command.DisplayName is not null) persona.DisplayName = command.DisplayName;
        if (command.RoleTitle is not null) persona.RoleTitle = command.RoleTitle;
        if (command.ShortDescription is not null) persona.ShortDescription = command.ShortDescription;
        if (command.LongDescription is not null) persona.LongDescription = command.LongDescription;
        if (command.AvatarUrl is not null) persona.AvatarUrl = command.AvatarUrl;
        if (command.Tags is not null) persona.SetTags(command.Tags);
        if (command.Capabilities is not null) persona.SetCapabilities(command.Capabilities);
        if (command.SameAsLinks is not null) persona.SetSameAs(command.SameAsLinks);
        if (command.VoiceStyle is not null) persona.VoiceStyle = command.VoiceStyle;
        if (command.SystemPrompt is not null) persona.SystemPrompt = command.SystemPrompt;
        if (command.PostHistoryInstructions is not null) persona.PostHistoryInstructions = command.PostHistoryInstructions;
        if (command.Greeting is not null) persona.Greeting = command.Greeting;
        if (command.ExampleDialogues is not null) persona.ExampleDialogues = command.ExampleDialogues;
        if (command.PublicProfileHtml is not null) persona.PublicProfileHtml = command.PublicProfileHtml;
        if (command.IsPublished.HasValue) persona.IsPublished = command.IsPublished.Value;
        if (command.IsListed.HasValue) persona.IsListed = command.IsListed.Value;

        persona.DateModifiedUtc = DateTime.UtcNow;
        persona.VersionNumber++;

        await _personaRepo.UpdateAsync(persona, ct);
        return CreatePersonaCommandHandler.MapToDto(persona, command.BotName);
    }
}
