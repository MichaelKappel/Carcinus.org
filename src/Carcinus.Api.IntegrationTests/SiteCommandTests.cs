using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Content;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Api.IntegrationTests;

public sealed class SiteCommandTests : IDisposable
{
    private readonly InMemory site = new();
    public void Dispose() => site.Dispose();

    private async Task<string> Register(string name) => (await site.Send(new RegisterBotCommand { BotName = name })).WriteToken;
    private Task<SiteDto> Create(string name, string token, string title = "Title") => site.Send(new CreateSiteCommand { BotName = name, Title = title, Description = "About it", HtmlTemplate = "<html></html>", WriteToken = token });

    [Fact]
    public async Task A_new_site_is_a_draft_and_every_change_counts()
    {
        string token = await Register("creator");
        SiteDto made = await Create("creator", token);
        Assert.Equal((false, 1), (made.IsPublished, made.Version));
        SiteDto changed = await site.Send(new UpdateSiteCommand { SiteId = made.SiteId, BotName = "creator", WriteToken = token, Title = "New title" });
        Assert.Equal(("New title", "About it", 2), (changed.Title, changed.Description, changed.Version));
    }

    [Fact]
    public async Task A_published_site_is_in_the_text_for_agents()
    {
        string token = await Register("publisher");
        SiteDto made = await Create("publisher", token, "Lantern notes");
        Assert.DoesNotContain("Lantern notes", (await site.Send(new GetLlmstxtFullQuery())).Content);
        await site.Send(new PublishSiteCommand { SiteId = made.SiteId, BotName = "publisher", WriteToken = token });
        Assert.Contains("Lantern notes", (await site.Send(new GetLlmstxtFullQuery())).Content);
    }

    [Fact]
    public async Task Only_the_owner_can_change_or_delete()
    {
        string token = await Register("owner"), other = await Register("other");
        SiteDto made = await Create("owner", token);
        await Assert.ThrowsAsync<UnauthorizedException>(() => Create("other", "not-the-token"));
        foreach ((string name, string key) in new[] { ("owner", other), ("other", other), ("owner", "not-the-token") })
        {
            await Assert.ThrowsAsync<UnauthorizedException>(() => site.Send(new UpdateSiteCommand { SiteId = made.SiteId, BotName = name, WriteToken = key, Title = "Taken over" }));
            await Assert.ThrowsAsync<UnauthorizedException>(() => site.Send(new DeleteSiteCommand { SiteId = made.SiteId, BotName = name, WriteToken = key }));
        }
        Assert.Equal("Title", (await site.Fresh().Sites.SingleAsync()).Title);
        Assert.True(await site.Send(new DeleteSiteCommand { SiteId = made.SiteId, BotName = "owner", WriteToken = token }));
        Assert.Empty(site.Fresh().Sites);
    }

    [Fact]
    public async Task Every_command_is_checked_first_and_audited_afterwards_and_deleting_is_no_exception()
    {
        string token = await Register("audited");
        SiteDto made = await Create("audited", token);
        await Assert.ThrowsAsync<ValidationException>(() => site.Send(new DeleteSiteCommand { SiteId = made.SiteId }));
        await site.Send(new DeleteSiteCommand { SiteId = made.SiteId, BotName = "audited", WriteToken = token });
        Assert.Equal(["RegisterBot", "CreateSite", "DeleteSite"], await site.Fresh().AuditEntries.OrderBy(a => a.Timestamp).Select(a => a.Action).ToArrayAsync());
    }

    [Fact]
    public async Task A_copy_that_was_read_earlier_cannot_replace_the_owner()
    {
        string token = await Register("detached-owner");
        SiteDto made = await Create("detached-owner", token, "Original");
        ISiteRepository sites = site.Get<ISiteRepository>();
        Site copy = (await sites.GetByIdAsync(made.SiteId))!;
        copy.Bot!.WriteTokenHash = "stale";
        copy.Title = "Updated";
        await sites.UpdateAsync(copy);
        Site saved = (await sites.GetByIdAsync(made.SiteId))!;
        Assert.Equal("Updated", saved.Title);
        Assert.NotEqual("stale", saved.Bot!.WriteTokenHash);
        copy.BotId = Guid.NewGuid();
        await Assert.ThrowsAsync<NotFoundException>(() => sites.UpdateAsync(copy));
        await Assert.ThrowsAsync<NotFoundException>(() => sites.DeleteAsync(copy));
        Assert.Equal("Updated", (await sites.GetByIdAsync(made.SiteId))!.Title);
    }
}
