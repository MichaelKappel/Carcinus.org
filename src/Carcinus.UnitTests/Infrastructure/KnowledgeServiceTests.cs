using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class KnowledgeIngestionServiceTests
{
    private readonly IKnowledgeRepository _repo = Substitute.For<IKnowledgeRepository>();
    private readonly KnowledgeIngestionService _svc;

    public KnowledgeIngestionServiceTests() => _svc = new KnowledgeIngestionService(_repo);

    [Fact]
    public async Task IngestDocument_CreatesDocument()
    {
        IngestDocumentRequest req = new("My Doc", "Content here\n\nMore content.", "markdown");

        KnowledgeDocumentDto result = await _svc.IngestDocumentAsync(Guid.NewGuid(), req);

        result.Title.Should().Be("My Doc");
        result.SourceType.Should().Be("markdown");
        result.ChunkCount.Should().Be(2);
        await _repo.Received(1).AddDocumentAsync(Arg.Any<KnowledgeDocument>(), Arg.Any<CancellationToken>());
        await _repo.Received(1).AddChunksAsync(Arg.Any<IEnumerable<KnowledgeChunk>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IngestDocument_SanitizesFileName()
    {
        IngestDocumentRequest req = new("Doc", "Content", "text") { OriginalFileName = "../../etc/passwd.txt" };

        KnowledgeDocumentDto result = await _svc.IngestDocumentAsync(Guid.NewGuid(), req);

        result.OriginalFileName.Should().Contain("_");
        result.OriginalFileName.Should().NotContain("..");
    }

    [Fact]
    public async Task Query_ReturnsResults()
    {
        Guid kbId = Guid.NewGuid();
        List<KnowledgeChunk> chunks =
        [
            new() { ChunkId = Guid.NewGuid(), DocumentId = Guid.NewGuid(), ChunkText = "Content about testing" }
        ];
        _repo.SearchChunksAsync(kbId, "testing", 10, false, Arg.Any<CancellationToken>()).Returns(chunks);

        KnowledgeQueryRequest req = new("testing", 10);
        KnowledgeQueryResponse response = await _svc.QueryAsync(kbId, req);

        response.Query.Should().Be("testing");
        response.Results.Should().HaveCount(1);
    }

    [Fact]
    public async Task Query_EmptyQuery_ReturnsEmpty()
    {
        Guid kbId = Guid.NewGuid();
        _repo.SearchChunksAsync(kbId, "", 10, false, Arg.Any<CancellationToken>()).Returns([]);

        KnowledgeQueryRequest req = new("", 10);
        KnowledgeQueryResponse response = await _svc.QueryAsync(kbId, req);

        response.Results.Should().BeEmpty();
    }

    [Fact]
    public async Task IngestDocument_EmptyContent_NoChunks()
    {
        IngestDocumentRequest req = new("Empty Doc", "", "text");

        KnowledgeDocumentDto result = await _svc.IngestDocumentAsync(Guid.NewGuid(), req);

        result.ChunkCount.Should().Be(0);
    }
}

public sealed class PersonaEntityTests
{
    [Fact]
    public void SetAndGetTags_Roundtrips()
    {
        Persona p = new();
        p.SetTags(["AI", "infrastructure", "open-source"]);
        string[] tags = p.GetTagsArray();
        tags.Should().BeEquivalentTo(["AI", "infrastructure", "open-source"]);
    }

    [Fact]
    public void GetTagsArray_EmptyPersona_ReturnsEmpty()
    {
        Persona p = new();
        p.GetTagsArray().Should().BeEmpty();
    }

    [Fact]
    public void SetAndGetCapabilities_Roundtrips()
    {
        Persona p = new();
        p.SetCapabilities(["monitoring", "alerting"]);
        p.GetCapabilitiesArray().Should().BeEquivalentTo(["monitoring", "alerting"]);
    }

    [Fact]
    public void SetAndGetSameAs_Roundtrips()
    {
        Persona p = new();
        p.SetSameAs(["https://github.com/x", "https://x.com/y"]);
        p.GetSameAsArray().Should().BeEquivalentTo(["https://github.com/x", "https://x.com/y"]);
    }

    [Fact]
    public void CharacterBookEntry_Roundtrips()
    {
        CharacterBookEntry e = new()
        {
            Keys = "home,base,origin",
            Content = "The origin story",
            Priority = 5
        };
        e.GetKeysArray().Should().BeEquivalentTo(["home", "base", "origin"]);
    }

    [Fact]
    public void Persona_Defaults()
    {
        Persona p = new();
        p.IsPublished.Should().BeFalse();
        p.IsListed.Should().BeTrue();
        p.VersionNumber.Should().Be(1);
    }
}

public sealed class KnowledgeDtoTests
{
    [Fact]
    public void KnowledgeQueryResult_AllFields()
    {
        KnowledgeQueryResult r = new(
            Guid.NewGuid(), Guid.NewGuid(), "Test Doc", "snippet text", 0.85, "https://source.com", null);
        r.Title.Should().Be("Test Doc");
        r.Score.Should().Be(0.85);
        r.SourceUrl.Should().Be("https://source.com");
    }

    [Fact]
    public void KnowledgeQueryResponse_Empty()
    {
        KnowledgeQueryResponse r = new("test query", []);
        r.Query.Should().Be("test query");
        r.Results.Should().BeEmpty();
    }

    [Fact]
    public void KnowledgeBaseDto_AllFields()
    {
        KnowledgeBaseDto k = new(Guid.NewGuid(), Guid.NewGuid(), "KB Title", "Desc", 5, 100, DateTime.UtcNow, DateTime.UtcNow);
        k.DocumentCount.Should().Be(5);
        k.ChunkCount.Should().Be(100);
    }
}
