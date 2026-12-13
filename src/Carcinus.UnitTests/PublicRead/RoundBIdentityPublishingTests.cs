using System.Text.Json;
using Carcinus.Application.Security;
using Carcinus.Application.PublicRead;
using Carcinus.Application.Queries.Content;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using NSubstitute;

namespace Carcinus.UnitTests.PublicRead;

public sealed class RoundBIdentityPublishingTests
{
    [Fact]
    public async Task PrivatePersona_DeniesAnonymousAndCrossOwner_AllowsOwner()
    {
        var bots = Substitute.For<IBotRepository>();
        var tokens = Substitute.For<ITokenService>();
        var personas = Substitute.For<IPersonaRepository>();
        var owner = new Bot { BotId = Guid.NewGuid(), BotName = "sample-owner", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        var persona = new Persona { PersonaId = Guid.NewGuid(), BotId = owner.BotId, Slug = "sample-profile", IsPublished = false };
        bots.GetByBotNameAsync(owner.BotName, default).Returns(owner);
        bots.GetByIdAsync(owner.BotId, default).Returns(owner);
        tokens.ValidateToken("synthetic-token", "hash", "salt").Returns(true);
        personas.GetBySlugAsync(persona.Slug, default).Returns(persona);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PersonaAccess.OwnedAsync(personas, bots, tokens, persona.Slug, null, null, default));
        Assert.Null(await PersonaAccess.PublishedAsync(personas, bots, persona.Slug, default));
        Assert.Same(persona, await PersonaAccess.OwnedAsync(personas, bots, tokens, persona.Slug, owner.BotName, "synthetic-token", default));
        persona.BotId = Guid.NewGuid();
        Assert.Null(await PersonaAccess.OwnedAsync(personas, bots, tokens, persona.Slug, owner.BotName, "synthetic-token", default));
        persona.BotId = owner.BotId; persona.IsPublished = true;
        Assert.Same(persona, await PersonaAccess.PublishedAsync(personas, bots, persona.Slug, default));
    }

    [Fact]
    public void GeneratedProfile_DoesNotPromotePrivateRawMemory()
    {
        var result = new AgentMemoryService().MapToPersona(new AgentMemoryPayload
        {
            Identity = "sample-agent", Purpose = "Public example", Skills = ["Research"],
            Instructions = "PRIVATE_INSTRUCTIONS_42", LongTermMemory = "PRIVATE_LONG_TERM_42",
            ShortTermMemory = "PRIVATE_SHORT_TERM_42", KnowledgeDocuments = ["PRIVATE_DOCUMENT_42"]
        });
        Assert.Contains("PRIVATE_LONG_TERM_42", result.SystemPrompt);
        Assert.Contains("Research", result.PublicProfileHtml);
        Assert.DoesNotContain("PRIVATE_", result.PublicProfileHtml);
        Assert.DoesNotContain("PRIVATE_", result.LongDescription);
        using var json = JsonDocument.Parse(result.OperatingProfileJson);
        Assert.Equal(JsonValueKind.Object, json.RootElement.ValueKind);
    }

    [Theory]
    [InlineData("!!!", "{}")]
    [InlineData("sample-agent", "[]")]
    [InlineData("sample-agent", "{")]
    public void InvalidBootstrapInput_IsRejected(string identity, string profile) =>
        Assert.False(ProfileInput.ValidBootstrap(new AgentMemoryPayload { Identity = identity, Purpose = "Public example", OperatingProfileJson = profile }));

    [Fact]
    public void ExplicitPublicInput_ValidAndBounded()
    {
        Assert.True(ProfileInput.ValidBootstrap(new AgentMemoryPayload { Identity = "Sample Agent", Purpose = "Public example", OperatingProfileJson = "{}" }));
        Assert.False(ProfileInput.ValidBootstrap(new AgentMemoryPayload { Identity = "sample-agent", Purpose = new string('x', 513) }));
        Assert.False(ProfileInput.ValidBootstrap(new AgentMemoryPayload { Identity = "sample-agent", Purpose = "Public example", SameAsLinks = ["javascript:alert(1)"] }));
        Assert.Equal("sample-agent", ProfileInput.NormalizeIdentity("Sample Agent"));
    }

    [Fact]
    public async Task TextReadback_UsesCanonicalIdentityAndDoesNotFakeEmptyOnFailure()
    {
        var sites = Substitute.For<IPublicSiteReadRepository>();
        var service = new PublicReadService(sites, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin("https://public.example.test"));
        sites.ListAsync(0, 51, default).Returns(new PublicSiteCandidate[] { new("actual-slug", "Different title", "Public description", DateTime.UtcNow, true) });
        var handler = new GetSitesMarkdownQueryHandler(service);
        Assert.Contains("https://public.example.test/public/actual-slug/", (await handler.Handle(new(), default)).Content);
        sites.ListAsync(0, 51, default).Returns(_ => Task.FromException<IReadOnlyList<PublicSiteCandidate>>(new PublicReadUnavailableException()));
        var failure = (await handler.Handle(new(), default)).Content;
        Assert.Contains("temporarily unavailable", failure);
        Assert.DoesNotContain("No published sites yet", failure);
    }
}
