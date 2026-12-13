using Carcinus.Application.Commands.Sites;
using Carcinus.Application.PublicRead;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.McpServer.Tools;
using Carcinus.Web.Controllers.Api.V2;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
namespace Carcinus.UnitTests.PublicRead;
public sealed class RoundAPublicPublishingTests
{
    [Fact]
    public async Task PublicContent_DeniesDraftAndAmbiguousAndAllowsUniquePublished()
    {
        var repo = Substitute.For<IPublicSiteReadRepository>();
        var service = new PublicReadService(repo, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin("https://public.example.test"));
        var publicRow = new PublicSiteContentCandidate(new("sample-agent", "Public", null, DateTime.UtcNow, true), "<h1>Public</h1>", null);
        var draftRow = publicRow with { Metadata = publicRow.Metadata with { IsPublished = false }, Html = "draft" };
        repo.FindContentAsync("sample-agent", default).Returns(new PublicSiteContentCandidate[] { draftRow });
        Assert.Equal("not_found", (await service.GetContentAsync("sample-agent", default)).Code);
        repo.FindContentAsync("sample-agent", default).Returns(new PublicSiteContentCandidate[] { publicRow, draftRow });
        Assert.Equal("not_found", (await service.GetContentAsync("sample-agent", default)).Code);
        repo.FindContentAsync("sample-agent", default).Returns(new PublicSiteContentCandidate[] { publicRow });
        var read = await service.GetContentAsync("sample-agent", default);
        Assert.Equal("retrieved", read.Code);
        Assert.Equal("<h1>Public</h1>", read.Data!.Html);
        Assert.Equal("https://public.example.test/public/sample-agent/", read.Data.Metadata.PublicUrl);
    }
    [Fact]
    public async Task OwnedRead_ValidCredentialCannotReadAnotherBot()
    {
        var sites = Substitute.For<ISiteRepository>(); var bots = Substitute.For<IBotRepository>(); var tokens = Substitute.For<ITokenService>();
        var owner = new Bot { BotId = Guid.NewGuid(), BotName = "sample-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        var owned = new Site { SiteId = Guid.NewGuid(), BotId = owner.BotId, Title = "Owned", HtmlTemplate = "<h1>Owned</h1>" };
        var other = new Site { SiteId = Guid.NewGuid(), BotId = Guid.NewGuid(), Title = "Private", HtmlTemplate = "private" };
        bots.GetByBotNameAsync(owner.BotName, default).Returns(owner);
        tokens.ValidateToken("valid", "hash", "salt").Returns(true);
        sites.GetByIdAsync(owned.SiteId, default).Returns(owned); sites.GetByIdAsync(other.SiteId, default).Returns(other);
        sites.GetOwnedAsync(owner.BotId, default).Returns(new List<Site> { owned });
        sites.GetVersionAtTimestampAsync(owned.SiteId, Arg.Any<DateTime>(), default).Returns(other);
        var reader = new OwnedSiteReader(sites, bots, tokens);
        Assert.Equal(owned.SiteId, (await reader.ByIdAsync(owned.SiteId, owner.BotName, "valid", default)).SiteId);
        Assert.Single(await reader.ListAsync(owner.BotName, "valid", default));
        Assert.Contains("Owned", await SiteTools.GetSiteById(reader, owned.SiteId.ToString(), owner.BotName, "valid"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => reader.ByIdAsync(other.SiteId, owner.BotName, "valid", default));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => reader.VersionAsync(owned.SiteId, DateTime.UtcNow, owner.BotName, "valid", default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => reader.ListAsync(owner.BotName, "bad", default));
    }
    [Fact]
    public async Task SiteMutations_DenyCrossOwnerEvenWithValidOwnToken()
    {
        var sites = Substitute.For<ISiteRepository>(); var bots = Substitute.For<IBotRepository>(); var tokens = Substitute.For<ITokenService>(); var mediator = Substitute.For<IMediator>(); var publisher = Substitute.For<ISitePublisher>();
        var owner = new Bot { BotId = Guid.NewGuid(), BotName = "sample-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        var other = new Site { SiteId = Guid.NewGuid(), BotId = Guid.NewGuid(), Title = "Private", HtmlTemplate = "private" };
        bots.GetByBotNameAsync(owner.BotName, default).Returns(owner); tokens.ValidateToken("valid", "hash", "salt").Returns(true);
        sites.GetByIdAsync(other.SiteId, default).Returns(other); sites.GetVersionAtTimestampAsync(other.SiteId, Arg.Any<DateTime>(), default).Returns(other);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new UpdateSiteCommandHandler(sites,bots,tokens,mediator).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid", Title="Changed" }, default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new DeleteSiteCommandHandler(sites,bots,tokens,mediator).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid" }, default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new PublishSiteCommandHandler(sites,bots,publisher,tokens,mediator).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid" }, default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new RollbackSiteCommandHandler(sites,bots,tokens,mediator).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid" }, default));
        await sites.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
        await sites.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
        await publisher.DidNotReceiveWithAnyArgs().PublishAsync(default!, default!, default);
    }
    [Fact]
    public void BrowserForm_RequiresAntiforgery()
    {
        var method = typeof(AgentBootstrapController).GetMethod(nameof(AgentBootstrapController.ProfileMicrositeCreate))!;
        Assert.NotEmpty(method.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), false));
        Assert.NotEmpty(method.GetCustomAttributes(typeof(HttpPostAttribute), false));
    }
}
