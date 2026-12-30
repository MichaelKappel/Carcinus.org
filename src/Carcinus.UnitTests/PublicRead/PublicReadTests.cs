using Carcinus.Endpoints;
using Carcinus.Endpoints.Controllers;
using Carcinus.Endpoints.Filters;
using Carcinus.Endpoints.Middleware;
using System.Text;
using System.Text.Json;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.PublicRead;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Carcinus.UnitTests.PublicRead;

public sealed class PublicReadTests
{
    private readonly IPublicSiteReadRepository _sites = Substitute.For<IPublicSiteReadRepository>();
    private readonly IPublicTemplateIndex _templates = Substitute.For<IPublicTemplateIndex>();
    private PublicReadService Service => new(_sites, _templates, PublicReadService.ParseOrigin("https://public.example.test"));
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static PublicSiteCandidate Candidate(string slug = "sample-agent", bool published = true) => new(slug, "Public title", "Public description", new DateTime(2026, 12, 1), published);

    [Fact]
    public async Task List_IsBoundedAndFiltersDraftsAndInvalidSlugs()
    {
        _sites.ListAsync(0, 4, default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([Candidate(), Candidate("draft-agent", false), Candidate("../private"), Candidate("next-agent")]));
        PublicReadResult<PublicSitePage> result = await Service.ListSitesAsync(0, 3, default);
        Assert.Equal("retrieved", result.Code);
        PublicSitePage page = Assert.IsType<PublicSitePage>(result.Data);
        PublicSiteMetadata site = Assert.Single(page.Items);
        Assert.Equal("https://public.example.test/public/sample-agent/", site.PublicUrl);
        Assert.Equal(3, page.NextOffset);
        await _sites.Received(1).ListAsync(0, 4, default);
    }

    [Theory]
    [InlineData(-1, 20)]
    [InlineData(10001, 20)]
    [InlineData(0, 0)]
    [InlineData(0, 51)]
    public async Task InvalidPagination_DoesNotQueryRepository(int offset, int limit)
    {
        Assert.Equal("invalid_input", (await Service.ListSitesAsync(offset, limit, default)).Code);
        await _sites.DidNotReceiveWithAnyArgs().ListAsync(default, default, default);
    }

    [Fact]
    public async Task EndOfBoundedWindow_IsExplicit()
    {
        _sites.ListAsync(10000, 2, default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([Candidate(), Candidate("other-agent")]));
        PublicSitePage page = (await Service.ListSitesAsync(10000, 1, default)).Data!;
        Assert.True(page.LimitReached);
        Assert.Null(page.NextOffset);
    }

    [Fact]
    public async Task IndividualLookup_NormalizesAndBoundsPublicFields()
    {
        _sites.FindAsync("sample-agent", default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([Candidate() with { Title = new string('a', 600), Description = new string('b', 2100) }]));
        PublicReadResult<PublicSiteMetadata> result = await Service.GetSiteAsync(" SAMPLE-AGENT ", default);
        Assert.Equal("retrieved", result.Code);
        PublicSiteMetadata site = Assert.IsType<PublicSiteMetadata>(result.Data);
        Assert.Equal(512, site.Title.Length);
        Assert.Equal(2048, site.Description!.Length);
        Assert.Equal(DateTimeKind.Utc, site.UpdatedUtc.Kind);
        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(site, Json));
        Assert.Equal(new[] { "slug", "title", "description", "publicUrl", "updatedUtc" }.Order(), json.RootElement.EnumerateObject().Select(p => p.Name).Order());
    }

    [Theory]
    [InlineData("../private")]
    [InlineData("agent%2Fprivate")]
    [InlineData("a--b")]
    [InlineData("http://private.example.test")]
    [InlineData("ab")]
    [InlineData("")]
    public async Task InvalidSlug_DoesNotQueryRepository(string slug)
    {
        Assert.Equal("invalid_input", (await Service.GetSiteAsync(slug, default)).Code);
        await _sites.DidNotReceiveWithAnyArgs().FindAsync(default!, default);
    }

    [Fact]
    public async Task DraftMissingAndAmbiguous_AreIndistinguishable()
    {
        _sites.FindAsync("sample-agent", default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([Candidate(published: false)]));
        _sites.FindAsync("missing-agent", default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([]));
        _sites.FindAsync("duplicate-agent", default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([Candidate("duplicate-agent"), Candidate("duplicate-agent")]));
        foreach (string slug in new[] { "sample-agent", "missing-agent", "duplicate-agent" })
        {
            PublicReadResult<PublicSiteMetadata> result = await Service.GetSiteAsync(slug, default);
            Assert.Equal("not_found", result.Code);
            Assert.Null(result.Data);
        }
    }

    [Fact]
    public async Task Unavailable_IsNotEmpty()
    {
        _sites.ListAsync(0, 21, default).Returns(Task.FromException<IReadOnlyList<PublicSiteCandidate>>(new PublicReadUnavailableException()));
        JsonResult response = Assert.IsType<JsonResult>(await new PublicReadController(Service).ListSites(default));
        Assert.Equal(503, response.StatusCode);
        Assert.Equal("unavailable", JsonSerializer.SerializeToElement(response.Value, Json).GetProperty("code").GetString());
    }

    [Fact]
    public async Task EmptyList_IsSuccessful()
    {
        _sites.ListAsync(0, 21, default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([]));
        JsonResult response = Assert.IsType<JsonResult>(await new PublicReadController(Service).ListSites(default));
        Assert.Equal(200, response.StatusCode);
        Assert.Empty(JsonSerializer.SerializeToElement(response.Value, Json).GetProperty("data").GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task IndividualLookup_AnswersFoundMissingAndInvalid()
    {
        _sites.FindAsync("sample-agent", default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([Candidate()]));
        _sites.FindAsync("missing-agent", default).Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([]));
        foreach ((string slug, int status) in new[] { ("sample-agent", 200), ("missing-agent", 404), ("../private", 400) })
        {
            JsonResult response = Assert.IsType<JsonResult>(await new PublicReadController(Service).GetSite(slug, default));
            Assert.Equal(status, response.StatusCode);
        }
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.ListSitesAsync(0, 20, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.ListTemplatesAsync(cts.Token));
    }

    [Theory]
    [InlineData("https://name:secret@example.test")]
    [InlineData("https://example.test/path")]
    [InlineData("https://example.test/?x=y")]
    [InlineData("http://example.test")]
    [InlineData("file:///tmp/")]
    public void Origin_RejectsNonOriginValues(string origin) => Assert.Throws<ArgumentException>(() => PublicReadService.ParseOrigin(origin));

    [Fact]
    public async Task EmbeddedTemplates_ArePublicAndDoNotReadSql()
    {
        PublicReadService service = new PublicReadService(_sites, new EmbeddedPublicTemplateIndex(), PublicReadService.ParseOrigin(null));
        JsonResult response = Assert.IsType<JsonResult>(await new PublicReadController(service).ListTemplates(default));
        Assert.Equal(200, response.StatusCode);
        PublicReadResult<PublicTemplateMetadata[]> result = Assert.IsType<PublicReadResult<PublicTemplateMetadata[]>>(response.Value);
        Assert.NotEmpty(result.Data!);
        Assert.All(result.Data!, t => Assert.StartsWith("https://carcinus.org/templates/", t.PublicUrl));
        await _sites.DidNotReceiveWithAnyArgs().ListAsync(default, default, default);
        await _sites.DidNotReceiveWithAnyArgs().FindAsync(default!, default);
    }

    [Theory]
    [InlineData("{\"templates\":[{\"key\":\"../private\",\"displayName\":\"x\",\"description\":\"x\",\"agentType\":\"x\",\"version\":\"1\"}]}")]
    [InlineData("{\"templates\":[null]}")]
    [InlineData("{")]
    public async Task InvalidIndex_FailsClosed(string json)
    {
        _templates.Open().Returns(_ => new MemoryStream(Encoding.UTF8.GetBytes(json)));
        Assert.Equal("unavailable", (await Service.ListTemplatesAsync(default)).Code);
    }

    [Fact]
    public async Task MissingIndex_FailsClosed()
    {
        _templates.Open().Returns((Stream?)null);
        Assert.Equal("unavailable", (await Service.ListTemplatesAsync(default)).Code);
    }

    [Theory]
    [InlineData(65536, "retrieved")]
    [InlineData(65537, "unavailable")]
    public async Task TemplateIndex_EnforcesByteLimit(int byteCount, string expectedCode)
    {
        const string json = "{\"templates\":[]}";
        byte[] bytes = Encoding.UTF8.GetBytes(json.PadRight(byteCount, ' '));
        _templates.Open().Returns(_ => new MemoryStream(bytes));
        Assert.Equal(expectedCode, (await Service.ListTemplatesAsync(default)).Code);
    }

    [Fact]
    public async Task TemplateIndex_AllowlistExcludesExtraFields()
    {
        const string json = "{\"templates\":[{\"key\":\"sample-template\",\"displayName\":\"x\",\"description\":\"x\",\"agentType\":\"x\",\"version\":\"1\",\"secret\":\"synthetic-secret\"}]}";
        _templates.Open().Returns(_ => new MemoryStream(Encoding.UTF8.GetBytes(json)));
        PublicReadResult<PublicTemplateMetadata[]> result = await Service.ListTemplatesAsync(default);
        Assert.Equal("retrieved", result.Code);
        Assert.DoesNotContain("synthetic-secret", JsonSerializer.Serialize(result, Json));
    }

    [Fact]
    public async Task Repository_FiltersPublicationAndAmbiguousSites_WithoutWritesOrRawContent()
    {
        DbContextOptions<SiteFactoryDbContext> options = new DbContextOptionsBuilder<SiteFactoryDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using SiteFactoryDbContext db = new SiteFactoryDbContext(options);
        Site Make(string slug, bool published, Bot? bot = null)
        {
            bot ??= new Bot { BotId = Guid.NewGuid(), BotName = slug, ContactEmail = "private@example.test", WriteTokenHash = "synthetic-secret", WriteTokenSalt = "synthetic-salt" };
            return new Site { SiteId = Guid.NewGuid(), BotId = bot.BotId, Bot = bot, Title = "Public", Description = "Public", IsPublished = published, HtmlTemplate = "private-raw-html", MarkdownContent = "private-raw-markdown" };
        }
        Site duplicate = Make("duplicate-agent", true);
        Site mixed = Make("mixed-agent", true);
        db.Sites.AddRange(Make("published-agent", true), Make("draft-agent", false), duplicate,
            Make("duplicate-agent", true, duplicate.Bot), mixed, Make("mixed-agent", false, mixed.Bot));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        EfPublicSiteReadRepository repo = new EfPublicSiteReadRepository(db, NullLogger<EfPublicSiteReadRepository>.Instance);
        PublicReadService service = new PublicReadService(repo, _templates, PublicReadService.ParseOrigin(null));
        PublicSitePage page = (await service.ListSitesAsync(0, 20, default)).Data!;
        Assert.Equal("published-agent", Assert.Single(page.Items).Slug);
        Assert.Equal("not_found", (await service.GetSiteAsync("draft-agent", default)).Code);
        Assert.Equal("not_found", (await service.GetSiteAsync("duplicate-agent", default)).Code);
        Assert.Equal("not_found", (await service.GetSiteAsync("mixed-agent", default)).Code);
        string serialized = JsonSerializer.Serialize(page, Json);
        foreach (string forbidden in new[] { "private@example.test", "synthetic-secret", "synthetic-salt", "private-raw-html", "private-raw-markdown", "siteId", "botId" }) Assert.DoesNotContain(forbidden, serialized);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(6, await db.Sites.CountAsync());
    }
}
