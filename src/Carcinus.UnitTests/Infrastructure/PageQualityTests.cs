using Carcinus.Infrastructure.Services;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class PageQualityTests
{
    private const string Title = "A title that says enough", About = "A description that is long enough to tell what this page offers";
    private const string Good = "<title>T</title><meta name=\"description\" content=\"D\"><link rel=\"canonical\" href=\"https://carcinus.org/\"><script type=\"application/ld+json\">{}</script><meta property=\"og:title\" content=\"T\"><meta name=\"twitter:card\" content=\"summary\">";
    private static DateTime DaysAgo(int days) => DateTime.UtcNow.AddDays(-days);

    [Fact]
    public void A_complete_head_passes()
    {
        HeadReport head = PageQuality.CheckHead(Good);
        Assert.Equal((true, 100), (head.Passes, head.Score));
    }

    [Theory]
    [InlineData("<title>T</title>", "title")]
    [InlineData("<meta name=\"description\" content=\"D\">", "description")]
    [InlineData("<link rel=\"canonical\" href=\"https://carcinus.org/\">", "canonical")]
    [InlineData("<script type=\"application/ld+json\">{}</script>", "JSON-LD")]
    [InlineData("<meta property=\"og:title\" content=\"T\">", "OpenGraph")]
    [InlineData("<meta name=\"twitter:card\" content=\"summary\">", "Twitter")]
    public void Each_missing_part_is_named_and_costs_a_sixth(string part, string name)
    {
        HeadReport head = PageQuality.CheckHead(Good.Replace(part, ""));
        Assert.Contains(name, Assert.Single(head.Warnings));
        Assert.Equal((false, 83), (head.Passes, head.Score));
    }

    [Fact]
    public void A_good_page_of_today_gets_everything()
    {
        QualityReport page = PageQuality.Evaluate(Good, Title, About, 3, DaysAgo(0));
        Assert.Empty(page.Errors.Concat(page.Warnings));
        Assert.Equal((true, 100), (page.Passes, page.Score));
    }

    [Fact]
    public void An_error_keeps_the_score_low_whatever_else_is_right()
    {
        foreach (string? title in new[] { null, "", "Hi", "TODO: write a title" })
        {
            QualityReport page = PageQuality.Evaluate(Good, title, About, 3, DaysAgo(0));
            Assert.NotEmpty(page.Errors);
            Assert.Equal((false, 40), (page.Passes, page.Score));
        }
    }

    [Theory]
    [InlineData("Short", "", 2, 0, "at least 30")]
    [InlineData(null, "", 2, 0, "at least 30")]
    [InlineData("lorem ipsum dolor sit amet, and so on and on", "", 2, 0, "Description contains")]
    [InlineData(About, "<a href='https://example.com'>x</a>", 2, 0, "HTML content contains")]
    [InlineData(About, "", 0, 0, "sameAs")]
    [InlineData(About, "", 2, 45, "45 days")]
    public void What_could_be_better_is_a_warning_and_no_error(string? about, string more, int links, int days, string warning)
    {
        QualityReport page = PageQuality.Evaluate(Good + more, Title, about, links, DaysAgo(days));
        Assert.Contains(warning, Assert.Single(page.Warnings));
        Assert.Empty(page.Errors);
    }

    [Fact]
    public void Links_and_a_recent_change_add_to_the_score()
    {
        int Score(int links, int days) => PageQuality.Evaluate("<title>T</title>", Title, About, links, DaysAgo(days)).Score;
        Assert.Equal((16, 21, 26, 21), (Score(1, 8), Score(2, 8), Score(3, 8), Score(1, 6)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 15)]
    [InlineData(10, 50)]
    [InlineData(1000, 50)]
    public void Visits_count_up_to_a_half(int views, int traffic)
    {
        GrowthScore score = GrowthScore.Of(PageQuality.Evaluate(Good, Title, About, 3, DaysAgo(0)), views);
        Assert.Equal(new(traffic, 50, 5, 5), score);
        Assert.Equal(Math.Min(100, traffic + 60), score.Total);
    }
}
