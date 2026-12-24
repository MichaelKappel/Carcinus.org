using System.Text;
using Carcinus.Application.Discovery;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Carcinus.Web.Controllers;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace Carcinus.UnitTests.PublicRead;

public sealed class BrowserAgentInteractionTests
{
    [Fact]
    public async Task StrictFileReadPreservesBomAndLineEndings()
    {
        const string text = "\uFEFFReport\r\n  exact\n😀";
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        using var stream = new MemoryStream(bytes);
        var file = new FormFile(stream, 0, bytes.Length, "evidenceFile", "report.txt");
        Assert.Equal(text, await BrowserEvidenceInput.ReadAsync(null, file, default));
    }

    [Fact]
    public async Task RejectsInvalidUtf8AndAmbiguousEvidence()
    {
        using var stream = new MemoryStream(new byte[] { 0xc3, 0x28 });
        var file = new FormFile(stream, 0, stream.Length, "evidenceFile", "report.txt");
        Assert.Null(await BrowserEvidenceInput.ReadAsync(null, file, default));
        Assert.Null(await BrowserEvidenceInput.ReadAsync("also text", file, default));
        Assert.False(BrowserEvidenceInput.ValidText("a\0b"));
        Assert.False(BrowserEvidenceInput.ValidText("\ud800"));
        Assert.False(BrowserEvidenceInput.ValidText(new string('a', 250001)));
    }

    [Fact]
    public async Task FileReadRejectsDeclaredLengthMismatch()
    {
        var file = Substitute.For<IFormFile>();
        file.Length.Returns(2L);
        file.OpenReadStream().Returns(_ => new MemoryStream(new byte[] { 65, 66, 67 }));
        Assert.Null(await BrowserEvidenceInput.ReadAsync(null, file, default));
        file.OpenReadStream().Returns(_ => new MemoryStream(new byte[] { 65 }));
        Assert.Null(await BrowserEvidenceInput.ReadAsync(null, file, default));
    }

    [Fact]
    public async Task CrossOwnerDeniedBeforeEvidencePersistence()
    {
        var personas = Substitute.For<IPersonaRepository>();
        var bots = Substitute.For<IBotRepository>();
        var tokens = Substitute.For<ITokenService>();
        var repo = Substitute.For<IKnowledgeRepository>();
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        bots.GetByBotNameAsync("test-agent", default).Returns(bot);
        tokens.ValidateToken("test-token", "hash", "salt").Returns(true);
        personas.GetBySlugAsync("other-persona", default).Returns(new Persona { PersonaId = Guid.NewGuid(), BotId = Guid.NewGuid(), Slug = "other-persona" });
        var controller = new EvidenceIntakeBrowserController(personas, bots, tokens, new KnowledgeIngestionService(repo)) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        controller.Request.ContentType = "multipart/form-data; boundary=test";
        var result = Assert.IsType<ViewResult>(await controller.Store("other-persona", "test-agent", "test-token", Guid.NewGuid(), "Title", "text", "Example", null, default));
        Assert.Equal(404, controller.Response.StatusCode);
        Assert.DoesNotContain("test-token", Assert.IsType<BrowserOperationReceipt>(result.Model).Data);
        await repo.DidNotReceive().AddAsync(Arg.Any<KnowledgeBase>(), Arg.Any<CancellationToken>());
        await repo.DidNotReceive().AddDocumentAsync(Arg.Any<KnowledgeDocument>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SharedPersistenceRejectsMalformedPacketBeforeCreatingBase()
    {
        var repo = Substitute.For<IKnowledgeRepository>();
        var svc = new KnowledgeIngestionService(repo);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.StoreForPersonaAsync(new Persona { PersonaId = Guid.NewGuid() }, new IngestDocumentRequest("Invalid", "{}", "uai-handoff", DocumentId: Guid.NewGuid()), default));
        await repo.DidNotReceive().AddAsync(Arg.Any<KnowledgeBase>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SiteToolCapabilityIsPublicReadOnlyAndDoesNotEnableRemote()
    {
        string[] abilities = ["webmcp_site_tools", "tool_invocation"];
        foreach (var id in new[] { "list_public_sites", "get_public_site", "list_templates" })
        {
            var result = CapabilityAdoption.Assess(true, id, abilities);
            Assert.Equal("candidate_only", result.Code);
            Assert.Equal("webmcp", result.Candidate!.Transport);
            Assert.Equal("none_requested", result.Candidate.Effect);
            Assert.False(result.Executed);
        }
        Assert.Equal("fallback_required", CapabilityAdoption.Assess(true, "join_network", abilities).Code);
        Assert.Equal("fallback_required", CapabilityAdoption.Assess(true, "publish_profile", abilities).Code);
    }
    [Fact]
    public void BrowserFormRejectsDuplicateUnknownAndUnexpectedFiles()
    {
        var request = new DefaultHttpContext().Request;
        request.ContentType = "application/x-www-form-urlencoded";
        request.Form = new FormCollection(new Dictionary<string, StringValues> { ["operation"] = "download" });
        Assert.True(BrowserFormBoundary.Valid(request, false, "operation"));
        request.Form = new FormCollection(new Dictionary<string, StringValues> { ["operation"] = new StringValues(new[] { "fetch", "download" }) });
        Assert.False(BrowserFormBoundary.Valid(request, false, "operation"));
        request.Form = new FormCollection(new Dictionary<string, StringValues> { ["tokenAlias"] = "synthetic" });
        Assert.False(BrowserFormBoundary.Valid(request, false, "operation"));
        request.Form = new FormCollection(new Dictionary<string, StringValues> { ["operation"] = "download" }, new FormFileCollection { new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "unexpected", "test.txt") });
        Assert.False(BrowserFormBoundary.Valid(request, false, "operation"));
        Assert.False(BrowserFormBoundary.Valid(request, true, "operation"));
    }

    [Fact]
    public async Task ExactDownloadPreservesBytesAndDeniesOtherOwners()
    {
        var personas = Substitute.For<IPersonaRepository>();
        var bots = Substitute.For<IBotRepository>();
        var tokens = Substitute.For<ITokenService>();
        var repo = Substitute.For<IKnowledgeRepository>();
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        bots.GetByBotNameAsync("test-agent", default).Returns(bot);
        tokens.ValidateToken("test-token", "hash", "salt").Returns(true);
        var persona = new Persona { PersonaId = Guid.NewGuid(), BotId = bot.BotId, Slug = "test-agent" };
        personas.GetBySlugAsync("test-agent", default).Returns(persona);
        personas.GetBySlugAsync("other-agent", default).Returns(new Persona { PersonaId = Guid.NewGuid(), BotId = Guid.NewGuid(), Slug = "other-agent" });
        var kb = new KnowledgeBase { KnowledgeBaseId = Guid.NewGuid(), PersonaId = persona.PersonaId };
        repo.GetByPersonaIdAsync(persona.PersonaId, default).Returns(kb);
        var service = new KnowledgeIngestionService(repo);
        var id = Guid.NewGuid();
        const string text = "\uFEFFReport\r\n exact 😀\n";
        KnowledgeDocument? saved = null;
        repo.When(x => x.AddDocumentAsync(Arg.Any<KnowledgeDocument>(), Arg.Any<CancellationToken>())).Do(x => saved = x.Arg<KnowledgeDocument>());
        await service.StoreForPersonaAsync(persona, new IngestDocumentRequest("Title", text, DocumentId: id), default);
        repo.GetDocumentByIdAsync(kb.KnowledgeBaseId, id, default).Returns(saved);
        EvidenceBrowserController Controller()
        {
            var controller = new EvidenceBrowserController(personas, bots, tokens, repo, service) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
            controller.Request.ContentType = "application/x-www-form-urlencoded";
            controller.Request.Form = new FormCollection(new Dictionary<string, StringValues> { ["operation"] = "download" });
            return controller;
        }
        var denied = Controller();
        Assert.IsType<ViewResult>(await denied.Read("other-agent", "test-agent", "test-token", "download", id, null, 0, default));
        Assert.Equal(404, denied.Response.StatusCode);
        var allowed = Controller();
        var file = Assert.IsType<FileContentResult>(await allowed.Read("test-agent", "test-agent", "test-token", "download", id, null, 0, default));
        Assert.Equal(Encoding.UTF8.GetBytes(text), file.FileContents);
        Assert.Equal("application/octet-stream", file.ContentType);
        Assert.Equal($"evidence-{id:D}.txt", file.FileDownloadName);
        Assert.Equal(MemoryRecord.ComputeChecksum(text), allowed.Response.Headers["X-Carcinus-Content-SHA256"].ToString());
        Assert.Equal("no-store", allowed.Response.Headers["Cache-Control"].ToString());
        saved!.Chunks.First().ChunkText = "tampered";
        var corrupt = Controller();
        Assert.IsType<ViewResult>(await corrupt.Read("test-agent", "test-agent", "test-token", "download", id, null, 0, default));
        Assert.Equal(409, corrupt.Response.StatusCode);
    }

    [Fact]
    public void SharedIngestRejectsUnrepresentableTextBeforeStorage()
    {
        Assert.True(KnowledgeIngestionService.ValidDocument(new IngestDocumentRequest("Title", "\uFEFFa\r\n😀")));
        Assert.False(KnowledgeIngestionService.ValidDocument(new IngestDocumentRequest("Title", "a\0b")));
        Assert.False(KnowledgeIngestionService.ValidDocument(new IngestDocumentRequest("Title", "\ud800")));
    }
    [Fact]
    public async Task ApiAndLocalEvidenceReadsDenyMismatchedKnowledgeBase()
    {
        var personas = Substitute.For<IPersonaRepository>();
        var bots = Substitute.For<IBotRepository>();
        var tokens = Substitute.For<ITokenService>();
        var repo = Substitute.For<IKnowledgeRepository>();
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        bots.GetByBotNameAsync("test-agent", default).Returns(bot);
        tokens.ValidateToken("test-token", "hash", "salt").Returns(true);
        var persona = new Persona { PersonaId = Guid.NewGuid(), BotId = bot.BotId, Slug = "test-agent" };
        personas.GetBySlugAsync("test-agent", default).Returns(persona);
        repo.GetByPersonaIdAsync(persona.PersonaId, default).Returns(new KnowledgeBase { PersonaId = Guid.NewGuid(), KnowledgeBaseId = Guid.NewGuid() });
        var service = new KnowledgeIngestionService(repo);
        var controller = new Carcinus.Web.Controllers.Api.V2.KnowledgeController(repo, service, personas, bots, tokens) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        controller.Request.Headers["X-Bot-Name"] = "test-agent";
        controller.Request.Headers["X-Site-Token"] = "test-token";
        Assert.IsType<NotFoundResult>(await controller.GetDocuments("test-agent", ct: default));
        Assert.IsType<NotFoundResult>(await controller.Fetch("test-agent", Guid.NewGuid(), default));
        Assert.IsType<NotFoundResult>(await controller.Query("test-agent", new KnowledgeQueryRequest("example"), default));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Carcinus.McpServer.Tools.GovernedEvidenceTools.FetchOwnedEvidence(service, personas, bots, tokens, repo, "test-agent", "test-agent", "test-token", Guid.NewGuid(), default));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Carcinus.McpServer.Tools.GovernedEvidenceTools.SearchOwnedEvidence(service, personas, bots, tokens, repo, "test-agent", "test-agent", "test-token", "example"));
        await repo.DidNotReceive().GetDocumentByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await repo.DidNotReceive().GetDocumentsByBaseIdAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}
