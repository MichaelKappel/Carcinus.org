using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class CharacterCardV2GeneratorTests
{
    private readonly CharacterCardV2Generator _gen;

    public CharacterCardV2GeneratorTests()
    {
        Dictionary<string, string?> settings = new()
        {
            ["Web:BaseUrl"] = "https://carcinus.org"
        };
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        _gen = new CharacterCardV2Generator(config);
    }

    [Fact]
    public void Generates_ValidSpec()
    {
        Persona p = MakePersona();
        CharacterCardV2 card = _gen.Generate(p);

        card.Spec.Should().Be("chara_card_v2");
        card.SpecVersion.Should().Be("2.0");
    }

    [Fact]
    public void IncludesPersonaData()
    {
        Persona p = MakePersona();
        CharacterCardV2 card = _gen.Generate(p);

        card.Data.Name.Should().Be("Test Persona");
        card.Data.Description.Should().Be("A test persona long description");
        card.Data.SystemPrompt.Should().Be("You are helpful.");
        card.Data.Tags.Should().Contain(["AI", "test"]);
        card.Data.Creator.Should().Be("Carcinus.org");
    }

    [Fact]
    public void IncludesExtensions()
    {
        Persona p = MakePersona();
        CharacterCardV2 card = _gen.Generate(p);

        card.Data.Extensions.Should().ContainKey("carcinus:personaUrl");
        card.Data.Extensions.Should().NotContainKey("carcinus:publicProfileUrl");
        card.Data.Extensions.Should().ContainKey("carcinus:lastUpdatedUtc");
    }

    [Fact]
    public void IncludesCharacterBook_WhenProvided()
    {
        Persona p = MakePersona();
        List<CharacterBookEntry> entries =
        [
            new() { Keys = "home,base", Content = "The home base of operations", Enabled = true, InsertionOrder = 0, Priority = 10 }
        ];

        CharacterCardV2 card = _gen.Generate(p, entries);
        card.Data.CharacterBook.Should().NotBeNull();
        card.Data.CharacterBook!.Should().HaveCount(1);
        card.Data.CharacterBook[0].Keys.Should().Contain(["home", "base"]);
    }

    [Fact]
    public void CharacterCard_IsSerializable()
    {
        Persona p = MakePersona();
        CharacterCardV2 card = _gen.Generate(p);
        string json = System.Text.Json.JsonSerializer.Serialize(card, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });

        json.Should().Contain("\"spec\":\"chara_card_v2\"");
        json.Should().Contain("\"spec_version\":\"2.0\"");
        json.Should().Contain("\"name\":\"Test Persona\"");
    }

    [Fact]
    public void VersionReflectsPersonaVersion()
    {
        Persona p = MakePersona();
        p.VersionNumber = 7;
        CharacterCardV2 card = _gen.Generate(p);
        card.Data.CharacterVersion.Should().Be("7");
    }

    private static Persona MakePersona() => new()
    {
        PersonaId = Guid.NewGuid(),
        Slug = "test-persona",
        DisplayName = "Test Persona",
        RoleTitle = "Test Role",
        ShortDescription = "Short desc",
        LongDescription = "A test persona long description",
        VoiceStyle = "Friendly",
        SystemPrompt = "You are helpful.",
        Greeting = "Hello!",
        ExampleDialogues = "User: Hi\nBot: Hello!",
        Tags = "AI,test",
        DateCreatedUtc = DateTime.UtcNow.AddDays(-10),
        DateModifiedUtc = DateTime.UtcNow,
        VersionNumber = 1,
        IsPublished = true
    };
}

public sealed class PersonaJsonLdGeneratorTests
{
    [Fact]
    public void GeneratesValidJsonLd()
    {
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Web:BaseUrl"] = "https://carcinus.org" }).Build();
        PersonaJsonLdGenerator gen = new(config);
        Persona p = new()
        {
            Slug = "test", DisplayName = "Test", ShortDescription = "A test",
            DateCreatedUtc = DateTime.UtcNow, DateModifiedUtc = DateTime.UtcNow
        };

        string jsonLd = gen.GenerateJsonLd(p);

        jsonLd.Should().Contain("@context");
        jsonLd.Should().Contain("https://schema.org");
        jsonLd.Should().Contain("ProfilePage");
        jsonLd.Should().Contain("Test");
    }

    [Fact]
    public void IncludesSameAsLinks()
    {
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Web:BaseUrl"] = "https://carcinus.org" }).Build();
        PersonaJsonLdGenerator gen = new(config);
        Persona p = new()
        {
            Slug = "test", DisplayName = "Test",
            DateCreatedUtc = DateTime.UtcNow, DateModifiedUtc = DateTime.UtcNow
        };
        p.SetSameAs(["https://github.com/x", "https://x.com/y"]);

        string jsonLd = gen.GenerateJsonLd(p);

        jsonLd.Should().Contain("sameAs");
        jsonLd.Should().Contain("github");
        jsonLd.Should().Contain("x.com");
    }

    [Fact]
    public void IncludesKnowsAbout()
    {
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Web:BaseUrl"] = "https://carcinus.org" }).Build();
        PersonaJsonLdGenerator gen = new(config);
        Persona p = new()
        {
            Slug = "test", DisplayName = "Test",
            DateCreatedUtc = DateTime.UtcNow, DateModifiedUtc = DateTime.UtcNow
        };
        p.SetCapabilities(["monitoring", "alerting"]);

        string jsonLd = gen.GenerateJsonLd(p);

        jsonLd.Should().Contain("knowsAbout");
        jsonLd.Should().Contain("monitoring");
    }

    [Fact]
    public void IncludesCreator()
    {
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Web:BaseUrl"] = "https://carcinus.org" }).Build();
        PersonaJsonLdGenerator gen = new(config);
        Persona p = new()
        {
            Slug = "test", DisplayName = "Test",
            DateCreatedUtc = DateTime.UtcNow, DateModifiedUtc = DateTime.UtcNow
        };

        string jsonLd = gen.GenerateJsonLd(p);

        jsonLd.Should().Contain("creator");
        jsonLd.Should().Contain("Carcinus.org");
    }
}

public sealed class PersonaManifestGeneratorTests
{
    [Fact]
    public void GeneratesCompleteManifest()
    {
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Web:BaseUrl"] = "https://carcinus.org" }).Build();
        PersonaManifestGenerator gen = new(config);
        Persona p = new()
        {
            Slug = "test", DisplayName = "Test Persona", DateModifiedUtc = DateTime.UtcNow
        };
        p.SetCapabilities(["support"]);
        p.SetTags(["AI"]);

        PersonaManifest m = gen.Generate(p);

        m.PersonaUrl.Should().Contain("/api/v2/personas/test");
        m.HtmlUrl.Should().BeEmpty();
        m.AuthenticationRequired.Should().BeTrue();
        m.CharacterCardUrl.Should().Contain("/character-card");
        m.JsonLdUrl.Should().Contain("/jsonld");
        m.ContentFormats.Should().NotContain("text/html");
        m.ContentFormats.Should().Contain("application/ld+json");
        m.Capabilities.Should().Contain("support");
        m.Tags.Should().Contain("AI");
    }
}
