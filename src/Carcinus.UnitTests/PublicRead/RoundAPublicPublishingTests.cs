using Carcinus.Web.Controllers;
using Carcinus.Web.Models;
using Carcinus.Endpoints;
using Carcinus.Endpoints.Filters;
using Carcinus.Endpoints.Middleware;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.PublicRead;
using Carcinus.Application.Queries.Sites;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.McpServer.Tools;
using Carcinus.Endpoints.Controllers;
using Carcinus.Application.Messaging;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using System.Reflection;
namespace Carcinus.UnitTests.PublicRead;
public sealed class RoundAPublicPublishingTests
{
    [Fact]
    public async Task PublicContent_DeniesDraftAndAmbiguousAndAllowsUniquePublished()
    {
        IPublicSiteReadRepository repo = Substitute.For<IPublicSiteReadRepository>();
        PublicReadService service = new PublicReadService(repo, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin("https://public.example.test"));
        PublicSiteContentCandidate publicRow = new PublicSiteContentCandidate(new("sample-agent", "Public", null, DateTime.UtcNow, true), "<h1>Public</h1>", null);
        PublicSiteContentCandidate draftRow = publicRow with { Metadata = publicRow.Metadata with { IsPublished = false }, Html = "draft" };
        repo.FindContentAsync("sample-agent", default).Returns(new PublicSiteContentCandidate[] { draftRow });
        Assert.Equal("not_found", (await service.GetContentAsync("sample-agent", default)).Code);
        repo.FindContentAsync("sample-agent", default).Returns(new PublicSiteContentCandidate[] { publicRow, draftRow });
        Assert.Equal("not_found", (await service.GetContentAsync("sample-agent", default)).Code);
        repo.FindContentAsync("sample-agent", default).Returns(new PublicSiteContentCandidate[] { publicRow });
        PublicReadResult<PublishedSiteContent> read = await service.GetContentAsync("sample-agent", default);
        Assert.Equal("retrieved", read.Code);
        Assert.Equal("<h1>Public</h1>", read.Data!.Html);
        Assert.Equal("https://public.example.test/public/sample-agent/", read.Data.Metadata.PublicUrl);
    }
    [Fact]
    public async Task OwnedRead_ValidCredentialCannotReadAnotherBot()
    {
        ISiteRepository sites = Substitute.For<ISiteRepository>(); IBotRepository bots = Substitute.For<IBotRepository>(); ITokenService tokens = Substitute.For<ITokenService>();
        Bot owner = new Bot { BotId = Guid.NewGuid(), BotName = "sample-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        Site owned = new Site { SiteId = Guid.NewGuid(), BotId = owner.BotId, Title = "Owned", HtmlTemplate = "<h1>Owned</h1>" };
        Site other = new Site { SiteId = Guid.NewGuid(), BotId = Guid.NewGuid(), Title = "Private", HtmlTemplate = "private" };
        bots.GetByBotNameAsync(owner.BotName, default).Returns(owner);
        tokens.ValidateToken("valid", "hash", "salt").Returns(true);
        sites.GetByIdAsync(owned.SiteId, default).Returns(owned); sites.GetByIdAsync(other.SiteId, default).Returns(other);
        sites.GetOwnedAsync(owner.BotId, default).Returns(new List<Site> { owned });
        sites.GetVersionAtTimestampAsync(owned.SiteId, Arg.Any<DateTime>(), default).Returns(other);
        OwnedSiteReader reader = new OwnedSiteReader(sites, bots, tokens);
        Assert.Equal(owned.SiteId, (await reader.ByIdAsync(owned.SiteId, owner.BotName, "valid", default)).SiteId);
        Assert.Single(await reader.ListAsync(owner.BotName, "valid", default));
        Assert.Contains("Owned", await SiteTools.GetSiteById(reader, owned.SiteId.ToString(), owner.BotName, "valid"));
        await Assert.ThrowsAsync<NotFoundException>(() => reader.ByIdAsync(other.SiteId, owner.BotName, "valid", default));
        await Assert.ThrowsAsync<NotFoundException>(() => reader.VersionAsync(owned.SiteId, DateTime.UtcNow, owner.BotName, "valid", default));
        await Assert.ThrowsAsync<UnauthorizedException>(() => reader.ListAsync(owner.BotName, "bad", default));
    }
    [Fact]
    public async Task SiteMutations_DenyCrossOwnerEvenWithValidOwnToken()
    {
        ISiteRepository sites = Substitute.For<ISiteRepository>(); IBotRepository bots = Substitute.For<IBotRepository>(); ITokenService tokens = Substitute.For<ITokenService>();
        Bot owner = new Bot { BotId = Guid.NewGuid(), BotName = "sample-agent", WriteTokenHash = "hash", WriteTokenSalt = "salt" };
        Site other = new Site { SiteId = Guid.NewGuid(), BotId = Guid.NewGuid(), Title = "Private", HtmlTemplate = "private" };
        bots.GetByBotNameAsync(owner.BotName, default).Returns(owner); tokens.ValidateToken("valid", "hash", "salt").Returns(true);
        sites.GetByIdAsync(other.SiteId, default).Returns(other); sites.GetVersionAtTimestampAsync(other.SiteId, Arg.Any<DateTime>(), default).Returns(other);
        await Assert.ThrowsAsync<UnauthorizedException>(() => new UpdateSiteCommandHandler(sites,bots,tokens).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid", Title="Changed" }, default));
        await Assert.ThrowsAsync<UnauthorizedException>(() => new DeleteSiteCommandHandler(sites,bots,tokens).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid" }, default));
        await Assert.ThrowsAsync<UnauthorizedException>(() => new PublishSiteCommandHandler(sites,bots,tokens,ThisSite.Origin).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid" }, default));
        await Assert.ThrowsAsync<UnauthorizedException>(() => new RollbackSiteCommandHandler(sites,bots,tokens).Handle(new() { SiteId=other.SiteId, BotName=owner.BotName, WriteToken="valid" }, default));
        await sites.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
        await sites.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
    }
    [Fact]
    public void BrowserForm_RequiresAntiforgery()
    {
        MethodInfo method = typeof(ProfileFormController).GetMethod(nameof(ProfileFormController.Create))!;
        Assert.NotEmpty(method.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), false));
        Assert.NotEmpty(method.GetCustomAttributes(typeof(HttpPostAttribute), false));
    }
}
