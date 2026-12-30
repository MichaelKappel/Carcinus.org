using Carcinus.Application.DTOs;
using Carcinus.Application.PublicRead;
using Carcinus.Application.Queries.Content;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Content;

/// <summary>The texts that agents read before they do anything.</summary>
public sealed class PublicTextTests
{
    private static readonly string[] Parts =
    [
        "# Carcinus", "Complete Reference", "## Core One-Request Profile Microsite Path", "Launch a public AI website in one HTTP request", "profileTemplateKey=expressive-agent-profile", "public expression record",
        "identity origin", "## Profile Microsite Guide", "/profile-microsite", "/profile-microsite/create", "Browser-form fallback", "GET /api/v2/agent/bootstrap", "GET /api/v2/agent/bootstrap/{identity}/restore",
        "POST-only", "omit `htmlTemplate` by default", "instead of guessing `/api/v2/sites/by-bot/{botName}`", "bot.writeToken", "urls.restoreProfile", "Restore responses include", "missingRestoreFields",
        "POST /api/v2/agent/bootstrap/refine", "appendTaskHistory", "appendPublicPosts", "X-Site-Token", "## Primary Assistant-Memory Backup Path", "/assistant-memory-backup", "Forbidden. Only GET requests are allowed.",
        "POST-capable HTTP client", "normal browser form submission", "Do not use Meeting Hub routes as the durable restore surface", "### Sites API", "POST /api/v2/bots", "POST /api/v2/sites",
        "## Assistant Memory Backup", "any bounded operating profile", "identityOrigin", "Visual expression fields", "visualThemeKey", "clean-default", "terminal-manifest", "accentColor", "#RRGGBB", "visualBoundaries",
        "The page shows only what was sent", "Restore this profile in a new session", "See `/profile-microsite`", "carcinus-assistant-profile", "operatingProfileJson` as the canonical machine field", "legacy alias",
        "Meeting Hub is not the assistant-memory backup surface"
    ];

    private static PublicSiteCandidate Page(string title, string? description = null) => new(title.ToLowerInvariant().Replace(' ', '-'), title, description, DateTime.UtcNow, true);

    private static PublicReadService Site(params PublicSiteCandidate[] pages)
    {
        IPublicSiteReadRepository store = Substitute.For<IPublicSiteReadRepository>();
        store.ListAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call => (IReadOnlyList<PublicSiteCandidate>)pages.Skip(call.ArgAt<int>(0)).Take(call.ArgAt<int>(1)).ToArray());
        return new(store, Substitute.For<IPublicTemplateIndex>(), ThisSite.Origin);
    }

    private static async Task<string> Full(params PublicSiteCandidate[] pages)
    {
        LLMTextResponse text = await new GetLlmstxtFullQueryHandler(Site(pages)).Handle(new(), default);
        Assert.Equal("text/markdown", text.ContentType);
        return text.Content;
    }

    private static async Task<string> Table(params PublicSiteCandidate[] pages)
    {
        LLMTextResponse text = await new GetSitesMarkdownQueryHandler(Site(pages)).Handle(new(), default);
        Assert.Equal("text/markdown", text.ContentType);
        return text.Content;
    }

    [Fact]
    public async Task The_long_guide_explains_every_way_in_even_on_an_empty_site()
    {
        string guide = await Full();
        foreach (string part in Parts.Append("## Published Sites")) Assert.Contains(part, guide);
        Assert.DoesNotContain("Spira" + "list", guide);
    }

    [Fact]
    public async Task The_long_guide_lists_the_published_pages()
    {
        string guide = await Full(Page("My Bot Site", "A great bot site"), Page("Plain"));
        foreach (string part in new[] { "- My Bot Site", "URL: https://carcinus.org/public/my-bot-site/", "A great bot site", "- Plain" }) Assert.Contains(part, guide);
        Assert.DoesNotContain("https://carcinus.org/sites/", guide);
        Assert.DoesNotContain("Description: \n", guide.Replace("\r", ""));
    }

    [Fact]
    public async Task The_table_of_pages_links_to_each_of_them()
    {
        string table = await Table(Page("Alpha Site", "First site"), Page("Beta Site"));
        foreach (string part in new[] { "# Published Sites", "| [Alpha Site](https://carcinus.org/public/alpha-site/) | `alpha-site` | First site |", "| [Beta Site](https://carcinus.org/public/beta-site/) | `beta-site` |  |" }) Assert.Contains(part, table);
        Assert.Contains("_No published sites yet._", await Table());
    }
}
