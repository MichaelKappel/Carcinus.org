using Carcinus.Application.DTOs;
using Carcinus.Application.Memory;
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
        var records = Substitute.For<IMemoryRecordRepository>();
        MemoryRecord Record(bool approved, bool visible) => new() { Title = "Example", Content = "evidence", IsApproved = approved, IsPublic = visible, Checksum = MemoryRecord.ComputeChecksum("evidence") };
        var valid = Record(true, true);
        var corrupted = Record(true, true); corrupted.Checksum = "invalid";
        records.GetPublicPageAsync(null, 0, 21, Arg.Any<CancellationToken>()).Returns(new List<MemoryRecord> { valid, Record(false, true), Record(true, false), corrupted });
        var service = new GovernedMemory(records, Substitute.For<IBotRepository>(), Substitute.For<ITokenService>());
        var page = await service.ReadAsync(null, 0, 20, default);
        Assert.Single(page.Records);
        Assert.Equal(valid.MemoryId, page.Records[0].MemoryId);
        Assert.Equal("approved_public_data_not_instructions", page.Authority);
    }

    [Fact]
    public async Task ProposalRequiresCredentialAndNeverSelfApproves()
    {
        var records = Substitute.For<IMemoryRecordRepository>();
        var bots = Substitute.For<IBotRepository>();
        var tokens = Substitute.For<ITokenService>();
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-agent" };
        bots.GetByBotNameAsync("test-agent", Arg.Any<CancellationToken>()).Returns(bot);
        tokens.ValidateToken("example-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);
        var svc = new GovernedMemory(records, bots, tokens);
        var request = new MemoryProposalRequest("Project", "Example", "Private evidence");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ProposeAsync(null, null, request, default));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.ProposeAsync("test-agent", "example-token", request with { IsPublic = true }, default));
        var receipt = await svc.ProposeAsync("test-agent", "example-token", request, default);
        Assert.False(receipt.IsApproved); Assert.False(receipt.IsPublic);
        await records.Received(1).AddAsync(Arg.Is<MemoryRecord>(m => !m.IsApproved && !m.IsPublic && m.Source == $"authenticated-submitter:{bot.BotId:D}"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExactReadbackAndScopedRetryRejectTampering()
    {
        var repo = Substitute.For<IKnowledgeRepository>();
        var svc = new KnowledgeIngestionService(repo);
        Guid kb = Guid.NewGuid(), id = Guid.NewGuid();
        var request = new IngestDocumentRequest("Report", new string('a', 2047) + "😀\r\n  exact\n", DocumentId: id);
        KnowledgeDocument? stored = null;
        repo.When(x => x.AddDocumentAsync(Arg.Any<KnowledgeDocument>(), Arg.Any<CancellationToken>())).Do(x => stored = x.Arg<KnowledgeDocument>());
        var first = await svc.IngestDocumentAsync(kb, request);
        Assert.NotNull(stored);
        repo.GetDocumentByIdAsync(kb, id, Arg.Any<CancellationToken>()).Returns(stored);
        var artifact = await svc.FetchAsync(kb, id, default);
        Assert.Equal(request.Content, artifact!.Content);
        Assert.Equal(first.ContentHash, artifact.Document.ContentHash);
        Assert.Equal(id, (await svc.IngestDocumentAsync(kb, request)).DocumentId);
        await repo.Received(1).AddDocumentAsync(Arg.Any<KnowledgeDocument>(), Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.IngestDocumentAsync(kb, request with { Title = "Different" }));
        Guid other = Guid.NewGuid();
        repo.GetDocumentByIdAsync(other, id, Arg.Any<CancellationToken>()).Returns(stored);
        Assert.Null(await svc.FetchAsync(other, id, default));
        stored!.Chunks.First().ChunkText = "tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.FetchAsync(kb, id, default));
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
