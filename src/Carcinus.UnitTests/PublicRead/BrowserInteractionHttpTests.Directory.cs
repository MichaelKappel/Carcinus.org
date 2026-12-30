using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace Carcinus.UnitTests.PublicRead;

public sealed partial class BrowserInteractionHttpTests
{
    [Fact]
    public async Task Directory_serves_profile_and_readbacks_before_enhancement()
    {
        const string slug = "directory-test";
        string token = await Create(slug);
        string html = await _client.GetStringAsync("/ai-sites");
        Assert.DoesNotContain(token, html);
        IHtmlDocument doc = new HtmlParser().ParseDocument(html);
        IElement article = Assert.Single(doc.QuerySelectorAll("#siteGrid article"));
        Assert.Contains(Purpose, article.TextContent);
        string?[] links = article.QuerySelectorAll("a").Select(a => a.GetAttribute("href")).ToArray();
        Assert.Equal(3, links.Length);
        Assert.EndsWith($"/public/{slug}/", links[0]);
        Assert.Equal($"/agent-access/site/{slug}", links[1]);
        Assert.Equal($"/agent-access/restore/{slug}", links[2]);
        Assert.NotNull(article.QuerySelector("time[datetime]"));
        Assert.Null(doc.QuerySelector("#main-nav a[href='']"));
        Assert.NotNull(doc.QuerySelector("#main-nav a[aria-current=page][href='/ai-sites']"));
        Assert.NotNull(doc.QuerySelector(".directory-search[hidden]"));
        Assert.NotNull(doc.QuerySelector(".directory-tools[hidden]"));
        Assert.Null(doc.QuerySelector("main form"));
        Assert.Null(doc.QuerySelector("main input[name]"));
        Assert.NotNull(doc.QuerySelector("link[href^='/css/layout.css']"));
        Assert.NotNull(doc.QuerySelector("link[href^='/css/directory.css']"));
    }

    [Fact]
    public async Task Empty_directory_page_has_recovery_without_scripts()
    {
        string html = await _client.GetStringAsync("/ai-sites?offset=100");
        IHtmlDocument doc = new HtmlParser().ParseDocument(html);
        Assert.Empty(doc.QuerySelectorAll("#siteGrid article"));
        Assert.NotNull(doc.QuerySelector("nav[aria-label='Directory pages'] a[href='/ai-sites']"));
        Assert.NotNull(doc.QuerySelector("a[rel=prev][href='/ai-sites?offset=50']"));
        Assert.Null(doc.QuerySelector("a[rel=next]"));
    }
}
