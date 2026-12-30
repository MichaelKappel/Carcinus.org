using Carcinus.Application.DTOs;
using Carcinus.Domain;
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
        result.ChunkCount.Should().Be(1);
        await _repo.Received(1).AddDocumentAsync(Arg.Is<KnowledgeDocument>(d => d.Chunks.Count == 1), Arg.Any<CancellationToken>());
    }

    // A character of two halves that falls on the border goes into the next part as a whole. A search would show half of it otherwise.
    [Fact]
    public async Task ALongTextIsNeverCutInsideACharacter()
    {
        KnowledgeDocument? stored = null;
        await _repo.AddDocumentAsync(Arg.Do<KnowledgeDocument>(d => stored = d), Arg.Any<CancellationToken>());
        string text = new string('a', KnowledgeIngestionService.ChunkSize - 1) + "\ud83e\udd80" + new string('b', KnowledgeIngestionService.ChunkSize);
        await _svc.IngestDocumentAsync(Guid.NewGuid(), new("Long", text, "text"));
        Assert.Equal(3, stored!.Chunks.Count);
        Assert.All(stored.Chunks, c => Assert.True(KnowledgeIngestionService.ValidExactText(c.ChunkText)));
        Assert.Equal(text, KnowledgeIngestionService.Reconstruct(stored));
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
        Guid docId = Guid.NewGuid();
        List<KnowledgeChunk> chunks =
        [
            new() { ChunkId = Guid.NewGuid(), DocumentId = docId, ChunkText = "Content about testing", Document = new KnowledgeDocument { DocumentId = docId, KnowledgeBaseId = kbId } }
        ];
        _repo.SearchChunksAsync(kbId, "testing", Arg.Any<string[]>(), 10, Arg.Any<CancellationToken>()).Returns(chunks);

        KnowledgeQueryRequest req = new("testing", 10);
        KnowledgeQueryResponse response = await _svc.QueryAsync(kbId, req);

        response.Query.Should().Be("testing");
        response.Results.Should().HaveCount(1);
    }

    [Fact]
    public async Task Query_RejectsMismatchedDocumentAndPreservesUnicodeExcerpt()
    {
        Guid kbId = Guid.NewGuid(), docId = Guid.NewGuid();
        KnowledgeDocument doc = new KnowledgeDocument { DocumentId = docId, KnowledgeBaseId = kbId };
        List<KnowledgeChunk> chunks =
        [
            new() { ChunkId = Guid.NewGuid(), DocumentId = Guid.NewGuid(), ChunkText = "wrong document", Document = doc },
            new() { ChunkId = Guid.NewGuid(), DocumentId = docId, ChunkText = new string('a', 199) + "😀", Document = doc },
            new() { ChunkId = Guid.NewGuid(), DocumentId = docId, ChunkText = "invalid\0text", Document = doc }
        ];
        _repo.SearchChunksAsync(kbId, "a", Arg.Any<string[]>(), 10, Arg.Any<CancellationToken>()).Returns(chunks);
        KnowledgeQueryResponse result = await _svc.QueryAsync(kbId, new KnowledgeQueryRequest("a"));
        Assert.Equal(new string('a', 199), Assert.Single(result.Results).Snippet);
        Assert.False(KnowledgeIngestionService.ValidQuery(new KnowledgeQueryRequest("a\0b")));
        Assert.False(KnowledgeIngestionService.ValidQuery(new KnowledgeQueryRequest("\ud800")));
    }

    [Fact]
    public async Task Query_ExcerptIncludesLateLiteralMatch()
    {
        Guid kbId = Guid.NewGuid(), docId = Guid.NewGuid();
        KnowledgeDocument doc = new KnowledgeDocument { DocumentId = docId, KnowledgeBaseId = kbId };
        string text = new string('a', 700) + "😀 Important finding" + new string('b', 300);
        _repo.SearchChunksAsync(kbId, "Important finding", Arg.Any<string[]>(), 10, Arg.Any<CancellationToken>()).Returns(new List<KnowledgeChunk>
        {
            new() { ChunkId = Guid.NewGuid(), DocumentId = docId, Document = doc, ChunkText = text }
        });
        KnowledgeQueryResponse result = await _svc.QueryAsync(kbId, new KnowledgeQueryRequest("Important finding"));
        string snippet = Assert.Single(result.Results).Snippet;
        Assert.Contains("Important finding", snippet);
        Assert.True(snippet.Length <= 200);
        Assert.True(KnowledgeIngestionService.ValidExactText(snippet));
    }

    [Fact]
    public async Task FittingMatchSurvivesSurrogateAtStartOfExcerpt()
    {
        string query = new string('x', 199);
        KnowledgeDocument doc = new KnowledgeDocument { DocumentId = Guid.NewGuid(), KnowledgeBaseId = Guid.NewGuid() };
        _repo.SearchChunksAsync(doc.KnowledgeBaseId, query, Arg.Any<string[]>(), 10, Arg.Any<CancellationToken>())
            .Returns(new List<KnowledgeChunk>
            {
                new() { ChunkId = Guid.NewGuid(), DocumentId = doc.DocumentId, Document = doc, ChunkText = "😀" + query }
            });
        KnowledgeQueryResponse response = await _svc.QueryAsync(doc.KnowledgeBaseId, new KnowledgeQueryRequest(query));
        Assert.Equal(query, Assert.Single(response.Results).Snippet);
    }

    [Theory]
    [InlineData("{\"item\":[\"\\u0000\"]}")]
    [InlineData("{\"\\uD800\":1}")]
    [InlineData("{\"item\":1,\"item\":2}")]
    public void RejectsAmbiguousOrLossyOperatingProfiles(string json)
    {
        Assert.False(ProfileInput.ValidOperatingProfile(json));
        Assert.True(ProfileInput.ValidOperatingProfile("{\"emoji\":\"\\uD83D\\uDE00\"}"));
    }

    [Fact]
    public void EvidenceRejectsMalformedMetadataAndDecodedPacketStrings()
    {
        Assert.False(KnowledgeIngestionService.ValidDocument(new IngestDocumentRequest("bad\0title", "text")));
        Assert.False(KnowledgeIngestionService.ValidDocument(new IngestDocumentRequest("title", "text", Tags: ["\ud800"])));
        Assert.False(KnowledgeIngestionService.ValidQuery(new KnowledgeQueryRequest("term", Tags: ["a\0b"])));
        const string packet = """
            {"uai_version":"1.0","profile":"uai.carcinus.profile.project-handoff.v1","message_id":"test","source":{"id":"example"},"body":{"text":"\ud800"}}
            """;
        Assert.False(KnowledgeIngestionService.ValidPacket(packet));
        Assert.True(KnowledgeIngestionService.ValidPacket(packet.Replace("\\ud800", "valid")));
        Assert.False(KnowledgeIngestionService.ValidPacket(packet.Replace("\\ud800", "\\u0000")));
    }

    [Fact]
    public async Task Query_EmptyQuery_Rejected()
    {
        Guid kbId = Guid.NewGuid();
        _repo.SearchChunksAsync(kbId, "", Arg.Any<string[]>(), 10, Arg.Any<CancellationToken>()).Returns([]);

        KnowledgeQueryRequest req = new("", 10);
        await Assert.ThrowsAsync<InvalidInputException>(() => _svc.QueryAsync(kbId, req));
    }

    [Fact]
    public async Task IngestDocument_EmptyContent_Rejected()
    {
        IngestDocumentRequest req = new("Empty Doc", "", "text");

        await Assert.ThrowsAsync<InvalidInputException>(() => _svc.IngestDocumentAsync(Guid.NewGuid(), req));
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

