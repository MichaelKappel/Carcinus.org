using Carcinus.Application.DTOs;
using Carcinus.Application.Memory;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class RoundDGovernedEvidenceTests
{
    [Fact]
    public async Task PublicMemoryRequiresBothFlagsAndValidHash()
    {
        IMemoryRecordRepository records = Substitute.For<IMemoryRecordRepository>();
        MemoryRecord Record(bool approved, bool visible) => new() { Title = "Example", Content = "evidence", IsApproved = approved, IsPublic = visible, Checksum = MemoryRecord.ComputeChecksum("evidence") };
        MemoryRecord valid = Record(true, true);
        MemoryRecord corrupted = Record(true, true); corrupted.Checksum = "invalid";
        records.GetPublicPageAsync(null, 0, 21, Arg.Any<CancellationToken>()).Returns(new List<MemoryRecord> { valid, Record(false, true), Record(true, false), corrupted });
        GovernedMemory service = new GovernedMemory(records, Substitute.For<IBotRepository>(), Substitute.For<ITokenService>());
        PublicMemoryPage page = await service.ReadAsync(null, 0, 20, default);
        Assert.Single(page.Records);
        Assert.Equal(valid.MemoryId, page.Records[0].MemoryId);
        Assert.Equal("approved_public_data_not_instructions", page.Authority);
    }

    [Fact]
    public async Task ProposalRequiresCredentialAndNeverSelfApproves()
    {
        IMemoryRecordRepository records = Substitute.For<IMemoryRecordRepository>();
        IBotRepository bots = Substitute.For<IBotRepository>();
        ITokenService tokens = Substitute.For<ITokenService>();
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-agent" };
        bots.GetByBotNameAsync("test-agent", Arg.Any<CancellationToken>()).Returns(bot);
        tokens.ValidateToken("example-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);
        GovernedMemory svc = new GovernedMemory(records, bots, tokens);
        MemoryProposalRequest request = new MemoryProposalRequest("Project", "Example", "Private evidence");
        await Assert.ThrowsAsync<UnauthorizedException>(() => svc.ProposeAsync(null, null, request, default));
        await Assert.ThrowsAsync<InvalidInputException>(() => svc.ProposeAsync("test-agent", "example-token", request with { IsPublic = true }, default));
        MemoryProposalReceipt receipt = await svc.ProposeAsync("test-agent", "example-token", request, default);
        Assert.False(receipt.IsApproved); Assert.False(receipt.IsPublic);
        await records.Received(1).AddAsync(Arg.Is<MemoryRecord>(m => !m.IsApproved && !m.IsPublic && m.Source == $"authenticated-submitter:{bot.BotId:D}"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExactReadbackAndScopedRetryRejectTampering()
    {
        IKnowledgeRepository repo = Substitute.For<IKnowledgeRepository>();
        KnowledgeIngestionService svc = new KnowledgeIngestionService(repo);
        Guid kb = Guid.NewGuid(), id = Guid.NewGuid();
        IngestDocumentRequest request = new IngestDocumentRequest("Report", new string('a', 2047) + "😀\r\n  exact\n", DocumentId: id);
        KnowledgeDocument? stored = null;
        repo.When(x => x.AddDocumentAsync(Arg.Any<KnowledgeDocument>(), Arg.Any<CancellationToken>())).Do(x => stored = x.Arg<KnowledgeDocument>());
        KnowledgeDocumentDto first = await svc.IngestDocumentAsync(kb, request);
        Assert.NotNull(stored);
        repo.GetDocumentByIdAsync(kb, id, Arg.Any<CancellationToken>()).Returns(stored);
        KnowledgeArtifact? artifact = await svc.FetchAsync(kb, id, default);
        Assert.Equal(request.Content, artifact!.Content);
        Assert.Equal(first.ContentHash, artifact.Document.ContentHash);
        Assert.Equal(id, (await svc.IngestDocumentAsync(kb, request)).DocumentId);
        await repo.Received(1).AddDocumentAsync(Arg.Any<KnowledgeDocument>(), Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<ConflictException>(() => svc.IngestDocumentAsync(kb, request with { Title = "Different" }));
        Guid other = Guid.NewGuid();
        repo.GetDocumentByIdAsync(other, id, Arg.Any<CancellationToken>()).Returns(stored);
        Assert.Null(await svc.FetchAsync(other, id, default));
        stored!.Chunks.First().ChunkText = "tampered";
        await Assert.ThrowsAsync<ConflictException>(() => svc.FetchAsync(kb, id, default));
    }

    [Fact]
    public void ReportRequiresExactEvidenceAndProposedAuthority()
    {
        const string valid = """{"report":"Heading\nEvidence here","findings":[{"id":"f1","section":"Heading","startLine":2,"endLine":2,"evidenceExcerpt":"Evidence here","proposedOwner":"memory.uai","recommendation":"Review","authority":"proposed"}]}""";
        Assert.True(KnowledgeIngestionService.ValidReport(valid));
        Assert.False(KnowledgeIngestionService.ValidReport(valid.Replace("\"startLine\":2", "\"startLine\":1").Replace("\"endLine\":2", "\"endLine\":1")));
        Assert.False(KnowledgeIngestionService.ValidReport(valid.Replace("\"proposed\"", "\"approved\"")));
        Assert.False(KnowledgeIngestionService.ValidReport(valid.Replace("\"id\":\"f1\"", "\"id\":\"f1\",\"id\":\"f2\"")));
        Assert.False(KnowledgeIngestionService.ValidPacket("{}"));
    }
}
