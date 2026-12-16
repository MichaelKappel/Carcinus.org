using Carcinus.Application.DTOs;
using FluentAssertions;

namespace Carcinus.UnitTests.Application;

public sealed class PersonaDtoTests
{
    [Fact]
    public void PersonaDto_AllFields()
    {
        Guid pid = Guid.NewGuid();
        Guid bid = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;

        PersonaDto d = new(pid, bid, "bot", "slug", "Display", "Role", "Short", "Long",
            "https://img.com/avatar.png", ["AI"], ["monitoring"], ["https://github.com/x"],
            true, true, 3, now.AddDays(-1), now);

        d.PersonaId.Should().Be(pid);
        d.BotId.Should().Be(bid);
        d.BotName.Should().Be("bot");
        d.Slug.Should().Be("slug");
        d.DisplayName.Should().Be("Display");
        d.IsPublished.Should().BeTrue();
        d.IsListed.Should().BeTrue();
        d.VersionNumber.Should().Be(3);
    }

    [Fact]
    public void CharacterCardV2_NullBook()
    {
        CharacterCardV2 card = new() { Data = new() { Name = "Test" } };
        card.Data.CharacterBook.Should().BeNull();
    }

    [Fact]
    public void CharacterBookEntryV2_Defaults()
    {
        CharacterBookEntryV2 e = new();
        e.Keys.Should().BeEmpty();
        e.Enabled.Should().BeTrue();
        e.Priority.Should().Be(0);
    }

    [Fact]
    public void KnowledgeQueryRequest_Defaults()
    {
        KnowledgeQueryRequest r = new("query");
        r.MaxResults.Should().Be(10);
        r.Tags.Should().BeNull();
        r.IncludeInactive.Should().BeFalse();
    }

    [Fact]
    public void IngestDocumentRequest_Defaults()
    {
        IngestDocumentRequest r = new("Title", "Content");
        r.SourceType.Should().Be("text");
        r.SourceUrl.Should().BeNull();
        r.Tags.Should().BeNull();
    }

    [Fact]
    public void PersonaManifest_Defaults()
    {
        PersonaManifest m = new();
        m.Capabilities.Should().BeEmpty();
        m.Tags.Should().BeEmpty();
        m.ContentFormats.Should().BeEquivalentTo(["application/json", "application/ld+json", "application/vnd.character-card.v2+json"]);
        m.HtmlUrl.Should().BeEmpty();
        m.OwnerRequiredFor.Should().BeEquivalentTo(["characterCardUrl", "knowledgeManifestUrl"]);
        m.AuthenticationRequired.Should().BeFalse();
    }
}
