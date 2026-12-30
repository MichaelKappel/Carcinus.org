using Carcinus.Application.Commands.Personas;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Personas;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using Carcinus.Application.Messaging;
using NSubstitute;

namespace Carcinus.UnitTests.Application;

public sealed class PersonaCommandHandlerTests
{
    private readonly IPersonaRepository _personaRepo = Substitute.For<IPersonaRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    [Fact]
    public async Task CreatePersona_ValidRequest_Persists()
    {
        SetupValidBot();
        SetupValidToken();

        CreatePersonaCommandHandler handler = new(_personaRepo, _botRepo, _tokenService);
        CreatePersonaCommand cmd = MakeCreateCommand();

        PersonaDto result = await handler.Handle(cmd, CancellationToken.None);

        result.DisplayName.Should().Be("Test Agent");
        result.Slug.Should().Be("test-agent");
        result.Tags.Should().Contain(["AI", "infrastructure"]);
        result.Capabilities.Should().Contain(["monitoring"]);
        await _personaRepo.Received(1).AddAsync(
            Arg.Is<Persona>(p => p.Slug == "test-agent"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreatePersona_BotNotFound_Throws()
    {
        _botRepo.GetByBotNameAsync("unknown", Arg.Any<CancellationToken>()).Returns((Bot?)null);

        CreatePersonaCommandHandler handler = new(_personaRepo, _botRepo, _tokenService);
        CreatePersonaCommand cmd = MakeCreateCommand();

        Func<Task> act = () => handler.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreatePersona_InvalidToken_Throws()
    {
        SetupValidBot();
        _tokenService.ValidateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        CreatePersonaCommandHandler handler = new(_personaRepo, _botRepo, _tokenService);
        CreatePersonaCommand cmd = MakeCreateCommand();

        Func<Task> act = () => handler.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task CreatePersona_SlugExists_Throws()
    {
        SetupValidBot();
        SetupValidToken();
        _personaRepo.ExistsBySlugAsync("test-agent", Arg.Any<CancellationToken>()).Returns(true);

        CreatePersonaCommandHandler handler = new(_personaRepo, _botRepo, _tokenService);
        CreatePersonaCommand cmd = MakeCreateCommand();

        Func<Task> act = () => handler.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ConflictException>().WithMessage("*PERSONA_SLUG_EXISTS*");
    }

    [Fact]
    public async Task UpdatePersona_ValidRequest_Updates()
    {
        SetupValidBot();
        SetupValidToken();
        Persona existing = MakePersona();
        _personaRepo.GetBySlugAsync("test-agent", Arg.Any<CancellationToken>()).Returns(existing);

        UpdatePersonaCommandHandler handler = new(_personaRepo, _botRepo, _tokenService);
        UpdatePersonaCommand cmd = new()
        {
            BotName = "testbot", WriteToken = "valid", Slug = "test-agent", DisplayName = "Updated Name"
        };

        PersonaDto result = await handler.Handle(cmd, CancellationToken.None);

        result.DisplayName.Should().Be("Updated Name");
        await _personaRepo.Received(1).UpdateAsync(Arg.Any<Persona>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdatePersona_NotFound_Throws()
    {
        SetupValidBot();
        SetupValidToken();
        _personaRepo.GetBySlugAsync("missing", Arg.Any<CancellationToken>()).Returns((Persona?)null);

        UpdatePersonaCommandHandler handler = new(_personaRepo, _botRepo, _tokenService);
        UpdatePersonaCommand cmd = new() { BotName = "testbot", WriteToken = "valid", Slug = "missing" };

        Func<Task> act = () => handler.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<NotFoundException>().WithMessage("*PERSONA_NOT_FOUND*");
    }

    [Fact]
    public async Task UpdatePersona_IncrementsVersion()
    {
        SetupValidBot();
        SetupValidToken();
        Persona existing = MakePersona();
        existing.VersionNumber = 3;
        _personaRepo.GetBySlugAsync("test-agent", Arg.Any<CancellationToken>()).Returns(existing);

        UpdatePersonaCommandHandler handler = new(_personaRepo, _botRepo, _tokenService);
        UpdatePersonaCommand cmd = new()
        {
            BotName = "testbot", WriteToken = "valid", Slug = "test-agent", DisplayName = "V4"
        };

        PersonaDto result = await handler.Handle(cmd, CancellationToken.None);

        result.VersionNumber.Should().Be(4);
    }

    [Fact]
    public async Task UpdatePersona_OtherOwner_DoesNotPersist()
    {
        SetupValidBot(); SetupValidToken();
        Persona other = MakePersona(); other.BotId = Guid.NewGuid();
        _personaRepo.GetBySlugAsync("test-agent", Arg.Any<CancellationToken>()).Returns(other);
        UpdatePersonaCommandHandler handler = new UpdatePersonaCommandHandler(_personaRepo, _botRepo, _tokenService);
        Func<Task> act = () => handler.Handle(new() { BotName = "testbot", WriteToken = "valid", Slug = "test-agent", DisplayName = "Denied" }, default);
        await act.Should().ThrowAsync<NotFoundException>();
        other.DisplayName.Should().Be("Test Agent");
        await _personaRepo.DidNotReceive().UpdateAsync(Arg.Any<Persona>(), Arg.Any<CancellationToken>());
    }

    private static readonly Guid OwnerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private void SetupValidBot()
    {
        Bot bot = new() { BotId = OwnerId, BotName = "testbot", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        _botRepo.GetByBotNameAsync("testbot", Arg.Any<CancellationToken>()).Returns(bot);
    }

    private void SetupValidToken() =>
        _tokenService.ValidateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(true);

    private static CreatePersonaCommand MakeCreateCommand() => new()
    {
        BotName = "testbot",
        Slug = "test-agent",
        DisplayName = "Test Agent",
        ShortDescription = "A test agent",
        Tags = ["AI", "infrastructure"],
        Capabilities = ["monitoring"],
        SameAsLinks = ["https://github.com/test"],
        VoiceStyle = "Professional",
        SystemPrompt = "You are a test agent.",
        WriteToken = "valid"
    };

    private static Persona MakePersona() => new()
    {
        PersonaId = Guid.NewGuid(),
        BotId = OwnerId,
        Slug = "test-agent",
        DisplayName = "Test Agent",
        IsPublished = true,
        DateCreatedUtc = DateTime.UtcNow.AddDays(-5),
        DateModifiedUtc = DateTime.UtcNow
    };
}
